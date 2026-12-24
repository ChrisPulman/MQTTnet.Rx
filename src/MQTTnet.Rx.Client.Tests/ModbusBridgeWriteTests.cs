// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
#if REACTIVE_SHIM
using IoT.Driver.ModbusRx.Reactive.Device;
using MQTTnet.Rx.Modbus.Reactive;
#else
using IoT.Driver.ModbusRx.Device;
using MQTTnet.Rx.Modbus;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using ModbusCreate = MQTTnet.Rx.Modbus.Reactive.Create;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using ModbusCreate = MQTTnet.Rx.Modbus.Create;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that MQTT-to-Modbus writes keep their order and survive failures.</summary>
public sealed class ModbusBridgeWriteTests
{
    /// <summary>The MQTT topic that carries the values to write.</summary>
    private const string Topic = "modbus/writes";

    /// <summary>A payload that is not a number.</summary>
    private const string MalformedPayload = "abc";

    /// <summary>The message of a failed write.</summary>
    private const string WriteFailure = "write failed";

    /// <summary>The first value to write.</summary>
    private const int FirstValue = 1;

    /// <summary>The second value to write.</summary>
    private const int SecondValue = 2;

    /// <summary>The third value to write.</summary>
    private const int ThirdValue = 3;

    /// <summary>The longest wait for an expected event.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a malformed payload or failed write does not stop synchronous writes.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SynchronousWrites_ContinueAfterFailuresAsync(bool resilient)
    {
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        using var client = new TopicSender(resilient);
        var written = new ValueRecorder<int>();
        var neighbour = new ValueRecorder<string>();
        var modbus = ModbusCreate.FromMaster(master);
        Action<ModbusIpMaster, int> writer = (_, value) =>
        {
            if (value == SecondValue)
            {
                throw new InvalidOperationException(WriteFailure);
            }

            written.Add(value);
        };
        using var writes = resilient
            ? client.Resilient.SubscribeWrite(modbus, Topic, ParseValue, writer)
            : client.Raw.SubscribeWrite(modbus, Topic, ParseValue, writer);
        using var other = client.Messages(Topic).Subscribe(
            message => neighbour.Add(message.ApplicationMessage.ConvertPayloadToString()));

        await client.SendAsync(Topic, FirstValue);
        await client.SendAsync(Topic, MalformedPayload);
        await client.SendAsync(Topic, SecondValue);
        await client.SendAsync(Topic, ThirdValue);

        await Assert.That(written.Values).IsEquivalentTo([FirstValue, ThirdValue]);
        await Assert.That(neighbour.Values).IsEquivalentTo(["1", MalformedPayload, "2", "3"]);
    }

    /// <summary>Verifies that asynchronous writes run one at a time in arrival order.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AsynchronousWrites_KeepArrivalOrderAsync(bool resilient)
    {
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        using var client = new TopicSender(resilient);
        var firstWrite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new ValueRecorder<int>();
        var written = new ValueRecorder<int>();
        var modbus = ModbusCreate.FromMaster(master);
        Func<ModbusIpMaster, int, Task> writer = async (_, value) =>
        {
            started.Add(value);
            if (value == FirstValue)
            {
                await firstWrite.Task.ConfigureAwait(false);
            }

            written.Add(value);
        };
        using var writes = resilient
            ? client.Resilient.SubscribeWrite(modbus, Topic, ParseValue, writer)
            : client.Raw.SubscribeWrite(modbus, Topic, ParseValue, writer);

        await client.SendAsync(Topic, FirstValue);
        await client.SendAsync(Topic, SecondValue);
        await client.SendAsync(Topic, ThirdValue);
        await Assert.That(started.Values).IsEquivalentTo([FirstValue]);

        firstWrite.SetResult();
        var values = await written.WaitForCountAsync(ThirdValue, Timeout);
        await Assert.That(values).IsEquivalentTo([FirstValue, SecondValue, ThirdValue]);
        await Assert.That(values[0]).IsEqualTo(FirstValue);
        await Assert.That(values[1]).IsEqualTo(SecondValue);
    }

    /// <summary>Verifies that a malformed payload or failed write does not stop asynchronous writes.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AsynchronousWrites_ContinueAfterFailuresAsync(bool resilient)
    {
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        using var client = new TopicSender(resilient);
        var written = new ValueRecorder<int>();
        var modbus = ModbusCreate.FromMaster(master);
        Func<ModbusIpMaster, int, Task> writer = async (_, value) =>
        {
            await Task.Yield();
            if (value == FirstValue)
            {
                throw new InvalidOperationException(WriteFailure);
            }

            written.Add(value);
        };
        using var writes = resilient
            ? client.Resilient.SubscribeWrite(modbus, Topic, ParseValue, writer)
            : client.Raw.SubscribeWrite(modbus, Topic, ParseValue, writer);

        await client.SendAsync(Topic, FirstValue);
        await client.SendAsync(Topic, SecondValue);
        await client.SendAsync(Topic, MalformedPayload);
        await client.SendAsync(Topic, ThirdValue);

        var values = await written.WaitForCountAsync(SecondValue, Timeout);
        await Assert.That(values).IsEquivalentTo([SecondValue, ThirdValue]);
    }

    /// <summary>Verifies that a message is reported when no master is connected.</summary>
    /// <param name="asynchronous">Whether to write asynchronously.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task MissingMaster_IsReportedAsync(bool asynchronous)
    {
        using var client = new TopicSender(false);
        using var modbus = new TestSignal<(bool Connected, Exception? Error, ModbusIpMaster? Master)>();
        var errors = new ValueRecorder<Exception>();
        var written = new ValueRecorder<int>();
        using var writes = Write(client, modbus, asynchronous, (_, value) => written.Add(value), errors.Add);

        await client.SendAsync(Topic, FirstValue);

        await Assert.That(errors.Values[0]).IsTypeOf<InvalidOperationException>();
        await Assert.That(errors.Values[0].Message).Contains(Topic);
        await Assert.That(written.Values).IsEmpty();
    }

    /// <summary>Verifies that a failed write replaces a master that the sequence owns.</summary>
    /// <param name="asynchronous">Whether to write asynchronously.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task FailedWrite_ReplacesOwnedMasterAsync(bool asynchronous)
    {
        using var simulator = new ModbusSimulator();
        using var client = new TopicSender(false);
        var masters = new ValueRecorder<ModbusIpMaster>();
        var errors = new ValueRecorder<Exception>();
        var used = new ValueRecorder<ModbusIpMaster>();
        var modbus = ModbusCreate.FromFactory(() =>
        {
            var master = simulator.CreateMaster();
            masters.Add(master);
            return master;
        });
        using var writes = Write(client, modbus, asynchronous, FailFirstValue, errors.Add);

        await client.SendAsync(Topic, FirstValue);
        await client.SendAsync(Topic, SecondValue);

        await Assert.That(errors.Values.Count).IsEqualTo(1);
        await Assert.That(masters.Values.Count).IsEqualTo(SecondValue);
        await Assert.That(masters.Values[0].IsDisposed).IsTrue();
        await Assert.That(used.Values[0]).IsSameReferenceAs(masters.Values[1]);

        void FailFirstValue(ModbusIpMaster master, int value)
        {
            if (value == FirstValue)
            {
                throw new IOException("connection lost");
            }

            used.Add(master);
        }
    }

    /// <summary>Verifies that a failed master sequence is subscribed again for the next message.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FailedMasterSequence_IsSubscribedAgainAsync()
    {
        using var simulator = new ModbusSimulator();
        using var client = new TopicSender(false);
        var offline = new IOException("device offline");
        var errors = new ValueRecorder<Exception>();
        var written = new ValueRecorder<int>();
        var attempts = 0;
        var modbus = ModbusCreate.FromFactory(() =>
        {
            attempts++;
            return attempts < ThirdValue ? throw offline : simulator.CreateMaster();
        });
        using var writes = Write(client, modbus, false, (_, value) => written.Add(value), errors.Add);

        await client.SendAsync(Topic, FirstValue);
        await client.SendAsync(Topic, SecondValue);

        await Assert.That(errors.Values.Count).IsEqualTo(1);
        await Assert.That(errors.Values[0].InnerException).IsSameReferenceAs(offline);
        await Assert.That(written.Values).IsEquivalentTo([SecondValue]);
    }

    /// <summary>Verifies that a write that fails after unsubscribing leaves no subscription behind.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task UnsubscribingDuringWrite_ReleasesMasterAsync()
    {
        using var simulator = new ModbusSimulator();
        using var client = new TopicSender(false);
        var masters = new ValueRecorder<ModbusIpMaster>();
        var modbus = ModbusCreate.FromFactory(() =>
        {
            var master = simulator.CreateMaster();
            masters.Add(master);
            return master;
        });
        IDisposable? writes = null;
        writes = Write(
            client,
            modbus,
            false,
            (_, _) =>
            {
                writes!.Dispose();
                throw new IOException("write ended late");
            },
            static _ => { });

        await client.SendAsync(Topic, FirstValue);

        await Assert.That(masters.Values.Count).IsEqualTo(SecondValue);
        foreach (var master in masters.Values)
        {
            await Assert.That(master.IsDisposed).IsTrue();
        }
    }

    /// <summary>Verifies that failures are traced without a callback and when the callback itself fails.</summary>
    /// <param name="useCallback">Whether to use a callback that throws.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Failures_AreTracedAsync(bool useCallback)
    {
        using var trace = TraceRecorder.Start();
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        using var client = new TopicSender(false);
        var text = $"write failure {Guid.NewGuid()}";
        Action<Exception>? onError = useCallback ? _ => throw new InvalidOperationException(text) : null;
        using var writes = Write(
            client,
            ModbusCreate.FromMaster(master),
            false,
            (_, _) => throw new IOException(useCallback ? WriteFailure : text),
            onError);

        await client.SendAsync(Topic, FirstValue);

        await trace.WaitForTextAsync(text, Timeout);
    }

    /// <summary>Verifies that the register and coil helpers report malformed payloads and keep writing.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TypedWrites_ReportMalformedPayloadsAsync(bool resilient)
    {
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        using var client = new TopicSender(resilient);
        var modbus = ModbusCreate.FromMaster(master);
        var errors = new ValueRecorder<Exception>();
        var written = new ValueRecorder<string>();
        Action<ModbusIpMaster, ushort, ushort> writeRegister = (_, _, value) => written.Add(value.ToString(CultureInfo.InvariantCulture));
        Action<ModbusIpMaster, ushort, ushort[]> writeRegisters = (_, _, values) => written.Add(string.Join(',', values));
        Action<ModbusIpMaster, ushort, bool> writeCoil = (_, _, value) => written.Add(value.ToString());
        Action<ModbusIpMaster, ushort, bool[]> writeCoils = (_, _, values) => written.Add(string.Join(',', values));
        string[] topics = ["single-register", "multiple-registers", "single-coil", "multiple-coils"];
        string[] payloads = ["1", "1,2", "true", "true,false"];
        using var register = resilient
            ? client.Resilient.SubscribeWriteSingleRegister(modbus, topics[0], 0, writeRegister, errors.Add)
            : client.Raw.SubscribeWriteSingleRegister(modbus, topics[0], 0, writeRegister, errors.Add);
        using var registers = resilient
            ? client.Resilient.SubscribeWriteMultipleRegisters(modbus, topics[1], 0, writeRegisters, errors.Add)
            : client.Raw.SubscribeWriteMultipleRegisters(modbus, topics[1], 0, writeRegisters, errors.Add);
        using var coil = resilient
            ? client.Resilient.SubscribeWriteSingleCoil(modbus, topics[^SecondValue], 0, writeCoil, errors.Add)
            : client.Raw.SubscribeWriteSingleCoil(modbus, topics[^SecondValue], 0, writeCoil, errors.Add);
        using var coils = resilient
            ? client.Resilient.SubscribeWriteMultipleCoils(modbus, topics[^1], 0, writeCoils, errors.Add)
            : client.Raw.SubscribeWriteMultipleCoils(modbus, topics[^1], 0, writeCoils, errors.Add);

        for (var i = 0; i < topics.Length; i++)
        {
            await client.SendAsync(topics[i], MalformedPayload);
            await client.SendAsync(topics[i], payloads[i]);
        }

        await Assert.That(errors.Values.Count).IsEqualTo(topics.Length);
        foreach (var error in errors.Values)
        {
            await Assert.That(error).IsTypeOf<FormatException>();
        }

        await Assert.That(written.Values).IsEquivalentTo(["1", "1,2", "True", "True,False"]);
    }

    /// <summary>Starts a write bridge through a standard client.</summary>
    /// <param name="client">Delivers the messages.</param>
    /// <param name="modbus">The Modbus master sequence.</param>
    /// <param name="asynchronous">Whether to use the asynchronous writer.</param>
    /// <param name="write">Writes one value.</param>
    /// <param name="onError">Receives failures.</param>
    /// <returns>The bridge subscription.</returns>
    private static IDisposable Write(
        TopicSender client,
        IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus,
        bool asynchronous,
        Action<ModbusIpMaster, int> write,
        Action<Exception>? onError)
    {
        Func<ModbusIpMaster, int, Task> writeAsync = (master, value) =>
        {
            write(master, value);
            return Task.CompletedTask;
        };
        return asynchronous
            ? client.Raw.SubscribeWrite(modbus, Topic, ParseValue, writeAsync, onError)
            : client.Raw.SubscribeWrite(modbus, Topic, ParseValue, write, onError);
    }

    /// <summary>Parses a payload as a number.</summary>
    /// <param name="payload">The MQTT payload.</param>
    /// <returns>The parsed number.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static int ParseValue(string payload) => int.Parse(payload, CultureInfo.InvariantCulture);
}
