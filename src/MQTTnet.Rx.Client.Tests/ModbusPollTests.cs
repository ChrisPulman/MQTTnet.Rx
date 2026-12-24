// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
using IoT.Driver.ModbusRx.Reactive.Device;
using MQTTnet.Rx.Modbus.Reactive;
#else
using IoT.Driver.ModbusRx.Device;
using MQTTnet.Rx.Modbus;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ModbusCreate = MQTTnet.Rx.Modbus.Reactive.Create;
#else
using ModbusCreate = MQTTnet.Rx.Modbus.Create;
#endif
using SerialState = (bool Connected, System.Exception? Error,
#if REACTIVE_SHIM
    IoT.Driver.ModbusRx.Reactive.Device.IModbusSerialMaster? Master);
#else
    IoT.Driver.ModbusRx.Device.IModbusSerialMaster? Master);
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies polling through Modbus masters that fail, disconnect or are replaced.</summary>
public sealed class ModbusPollTests
{
    /// <summary>The slave address of the serial device.</summary>
    private const byte SlaveAddress = 1;

    /// <summary>The value returned by successful reads.</summary>
    private const int Reading = 42;

    /// <summary>The number of queued faults that exhausts the retries of the driver transport once.</summary>
    private const int FaultCount = 4;

    /// <summary>The smallest share of a retry delay that remains after jitter.</summary>
    private const double SmallestShare = 0.8;

    /// <summary>The polling interval.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(1);

    /// <summary>The longest wait for an expected event.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a serial master survives a failed read and that the failure is reported.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SerialMaster_SurvivesFailedReadAsync(bool asynchronous)
    {
        var master = Substitute.For<IModbusSerialMaster>();
        var failure = new IOException("serial read failed");
        ushort[] registers = [Reading];
        _ = master.ReadHoldingRegistersAsync(SlaveAddress, 0, 1)
            .Returns(Task.FromException<ushort[]>(failure), Task.FromResult(registers));
        var errors = new ValueRecorder<Exception>();
        var readings = new ValueRecorder<ushort[]>();
        var source = asynchronous
            ? ObservableAsyncCreateExtensions.FromSerialMaster(master)
                .Poll(static serial => serial.ReadHoldingRegistersAsync(SlaveAddress, 0, 1), Interval, errors.Add)
                .ToObservable()
            : ModbusCreate.FromSerialMaster(master)
                .Poll(static serial => serial.ReadHoldingRegistersAsync(SlaveAddress, 0, 1), Interval, errors.Add);

        using (source.Subscribe(readings.Add))
        {
            var values = await readings.WaitForCountAsync(1, Timeout);
            await Assert.That(values[0]).IsSameReferenceAs(registers);
        }

        await Assert.That(errors.Values[0]).IsSameReferenceAs(failure);
        master.DidNotReceive().Dispose();
    }

    /// <summary>Verifies that read failures are traced when no callback is given.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task FailedRead_IsTracedWithoutCallbackAsync(bool asynchronous)
    {
        using var trace = TraceRecorder.Start();
        var text = $"poll failure {Guid.NewGuid()}";
        var master = Substitute.For<IModbusSerialMaster>();
        Func<IModbusSerialMaster, Task<int>> read = _ => Task.FromException<int>(new IOException(text));
        var source = asynchronous
            ? ObservableAsyncCreateExtensions.FromSerialMaster(master).Poll(read, Interval).ToObservable()
            : ModbusCreate.FromSerialMaster(master).Poll(read, Interval);

        using var subscription = source.Subscribe(static _ => { });

        await trace.WaitForTextAsync(text, Timeout);
    }

    /// <summary>Verifies that a failed read replaces a master that the sequence owns.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FailedRead_ReplacesOwnedMasterAsync()
    {
        using var simulator = new ModbusSimulator();
        var masters = new ValueRecorder<ModbusIpMaster>();
        var errors = new ValueRecorder<Exception>();
        var readings = new ValueRecorder<ushort[]>();
        for (var i = 0; i < FaultCount; i++)
        {
            simulator.QueueFault(ModbusSimulatorFaultKind.IOException);
        }

        var modbus = ModbusCreate.FromFactory(() =>
        {
            var master = simulator.CreateMaster();
            masters.Add(master);
            return master;
        });

        using var subscription = modbus.Poll(static master => master.ReadHoldingRegistersAsync(0, 1), Interval, errors.Add)
            .Subscribe(readings.Add);
        _ = await readings.WaitForCountAsync(1, Timeout);

        await Assert.That(errors.Values.Count).IsEqualTo(1);
        await Assert.That(masters.Values.Count).IsEqualTo(1 + 1);
        await Assert.That(masters.Values[0].IsDisposed).IsTrue();
        await Assert.That(masters.Values[1].IsDisposed).IsFalse();
    }

    /// <summary>Verifies that polling keeps a live master when a shared sequence does not repeat it.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FailedRead_KeepsMasterOfSharedSequenceAsync()
    {
        var master = Substitute.For<IModbusSerialMaster>();
        var reads = 0;
        var readings = new ValueRecorder<IModbusSerialMaster>();
        var source = new ScriptedObservable<SerialState>((subscription, observer) =>
        {
            if (subscription == 1)
            {
                observer.OnNext((true, null, master));
            }

            return new RecordingDisposable();
        });

        using var polling = source.Poll(
            serial => Interlocked.Increment(ref reads) == 1
                ? Task.FromException<IModbusSerialMaster>(new IOException("one failed read"))
                : Task.FromResult(serial),
            Interval,
            static _ => { }).Subscribe(readings.Add);
        var values = await readings.WaitForCountAsync(1, Timeout);

        await Assert.That(values[0]).IsSameReferenceAs(master);
        await Assert.That(source.SubscribeCount).IsEqualTo(1 + 1);
    }

    /// <summary>Verifies that a failed master sequence is reported and subscribed again.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FailedMasterSequence_IsSubscribedAgainAsync()
    {
        const int throwingSubscription = 2;
        var master = Substitute.For<IModbusSerialMaster>();
        var signalled = new InvalidOperationException("signalled");
        var thrown = new InvalidOperationException("thrown");
        var errors = new ValueRecorder<Exception>();
        var readings = new ValueRecorder<int>();
        var source = new ScriptedObservable<SerialState>((subscription, observer) =>
        {
            if (subscription == throwingSubscription)
            {
                throw thrown;
            }

            if (subscription == 1)
            {
                observer.OnError(signalled);
            }
            else
            {
                observer.OnNext((true, null, master));
            }

            return new RecordingDisposable();
        });

        using var polling = source.Poll(static _ => Task.FromResult(Reading), Interval, errors.Add).Subscribe(readings.Add);
        _ = await readings.WaitForCountAsync(1, Timeout);

        await Assert.That(errors.Values.Count).IsEqualTo(throwingSubscription);
        await Assert.That(errors.Values[0]).IsSameReferenceAs(signalled);
        await Assert.That(errors.Values[1]).IsSameReferenceAs(thrown);
    }

    /// <summary>Verifies that a read that ends after unsubscribing is neither delivered nor reported.</summary>
    /// <param name="failing">Whether the last read fails.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task UnsubscribingDuringRead_IgnoresResultAsync(bool failing)
    {
        var time = new ManualTimeProvider(TimeSpan.Zero);
        var errors = new ValueRecorder<Exception>();
        var readings = new ValueRecorder<int>();
        IDisposable? subscription = null;
        var poller = CreatePoller(
            read =>
            {
                if (read == 1)
                {
                    return Task.FromResult(read);
                }

                subscription!.Dispose();
                return failing ? Task.FromException<int>(new IOException("read ended late")) : Task.FromResult(read);
            },
            Interval,
            errors.Add,
            time);
        subscription = poller.Observe().Subscribe(readings.Add);

        time.Elapse();

        await Assert.That(readings.Values).IsEquivalentTo([1]);
        await Assert.That(errors.Values).IsEmpty();
        await Assert.That(time.Delays.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that repeated failures increase the delay and that a successful read resets it.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RepeatedFailures_IncreaseDelayAsync()
    {
        double[] expectedSeconds = [1, 2, 4, 5];
        var interval = TimeSpan.FromSeconds(expectedSeconds[0]);
        var time = new ManualTimeProvider(TimeSpan.Zero);
        var poller = CreatePoller(
            read => read <= expectedSeconds.Length
                ? Task.FromException<int>(new IOException("no reply"))
                : Task.FromResult(read),
            interval,
            static _ => { },
            time);

        using var subscription = poller.Observe().Subscribe(static _ => { });
        foreach (var expected in expectedSeconds)
        {
            await Assert.That(time.Delays[^1].TotalSeconds).IsBetween(expected * SmallestShare, expected);
            time.Elapse();
        }

        await Assert.That(time.Delays[^1]).IsEqualTo(interval);
    }

    /// <summary>Verifies that the next read follows immediately when a read outlasts the interval.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SlowRead_IsFollowedByMinimumDelayAsync()
    {
        var interval = TimeSpan.FromSeconds(1);
        var time = new ManualTimeProvider(interval);

        using var subscription = CreatePoller(Task.FromResult, interval, null, time).Observe().Subscribe(static _ => { });

        await Assert.That(time.Delays[0]).IsEqualTo(TimeSpan.FromMilliseconds(1));
    }

    /// <summary>Verifies that an interval longer than the usual limit is also the retry delay.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task LongInterval_LimitsRetryDelayAsync()
    {
        var interval = TimeSpan.FromMinutes(1);
        var time = new ManualTimeProvider(TimeSpan.Zero);
        var poller = CreatePoller(
            static _ => Task.FromException<int>(new IOException("no reply")),
            interval,
            static _ => { },
            time);

        using var subscription = poller.Observe().Subscribe(static _ => { });
        time.Elapse();

        await Assert.That(time.Delays[^1]).IsBetween(interval * SmallestShare, interval);
    }

    /// <summary>Verifies that a wait continues until a master connects and restarts after a disconnection.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Connection_WaitsForConnectedMasterAsync()
    {
        using var states = new TestSignal<SerialState>();
        var master = Substitute.For<IModbusSerialMaster>();
        using var connection = new ModbusMasterConnection<IModbusSerialMaster>(states, null);
        var firstWait = connection.WaitAsync(CancellationToken.None);

        states.OnNext((false, new IOException("offline"), master));
        await Assert.That(firstWait.IsCompleted).IsFalse();
        await Assert.That(connection.Current).IsNull();

        states.OnNext((true, null, master));
        await Assert.That(await firstWait.WaitAsync(Timeout)).IsSameReferenceAs(master);
        await Assert.That(connection.Current).IsSameReferenceAs(master);

        states.OnNext((false, null, null));
        await Assert.That(connection.WaitAsync(CancellationToken.None).IsCompleted).IsFalse();
        await Assert.That(connection.Error).IsNull();
    }

    /// <summary>Verifies the arguments of the polling operations.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Poll_ValidatesArgumentsAsync()
    {
        var modbus = ModbusCreate.FromSerialMaster(Substitute.For<IModbusSerialMaster>());
        IObservable<SerialState> missing = null!;
        IObservableAsync<SerialState> missingAsync = null!;

        await Assert.That(() => missing.Poll(static _ => Task.FromResult(Reading), Interval)).Throws<ArgumentNullException>();
        await Assert.That(() => missingAsync.Poll(static _ => Task.FromResult(Reading), Interval)).Throws<ArgumentNullException>();
        await Assert.That(() => modbus.Poll<IModbusSerialMaster, int>(null!, Interval)).Throws<ArgumentNullException>();
        await Assert.That(() => modbus.Poll(static _ => Task.FromResult(Reading), TimeSpan.Zero))
            .Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>Creates a poller for a serial master that uses numbered reads.</summary>
    /// <param name="readAsync">Creates the result of a read from its one-based number.</param>
    /// <param name="interval">The polling interval.</param>
    /// <param name="onError">Receives read failures.</param>
    /// <param name="time">Controls the delays.</param>
    /// <returns>The poller.</returns>
    private static ModbusPoller<IModbusSerialMaster, int> CreatePoller(
        Func<int, Task<int>> readAsync,
        TimeSpan interval,
        Action<Exception>? onError,
        TimeProvider time)
    {
        var reads = 0;
        return new(
            ModbusCreate.FromSerialMaster(Substitute.For<IModbusSerialMaster>()),
            _ =>
            {
                reads++;
                return readAsync(reads);
            },
            interval,
            onError,
            time);
    }

    /// <summary>Provides a subscription without resources.</summary>
    private sealed class RecordingDisposable : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose()
        {
        }
    }
}
