// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Reads repeatedly through the current master of a Modbus sequence.</summary>
/// <typeparam name="TMaster">The master type.</typeparam>
/// <typeparam name="TData">The type of one reading.</typeparam>
/// <param name="modbus">The master sequence.</param>
/// <param name="readAsync">Reads once through the current master.</param>
/// <param name="interval">The time between the start of two reads.</param>
/// <param name="onError">Receives read failures, or <see langword="null"/> to trace them.</param>
/// <param name="timeProvider">Measures and waits for the interval.</param>
internal sealed class ModbusPoller<TMaster, TData>(
    IObservable<(bool Connected, Exception? Error, TMaster? Master)> modbus,
    Func<TMaster, Task<TData>> readAsync,
    TimeSpan interval,
    Action<Exception>? onError,
    TimeProvider timeProvider)
    where TMaster : class, IModbusMaster
{
    /// <summary>The longest delay after repeated failures, unless the interval is longer.</summary>
    private static readonly TimeSpan MaximumRetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>The shortest wait between two reads.</summary>
    private static readonly TimeSpan MinimumDelay = TimeSpan.FromMilliseconds(1);

    /// <summary>Reports read failures.</summary>
    private readonly BridgeErrorReporter _errors = new(onError);

    /// <summary>Increases the delay after each failure in a row.</summary>
    private readonly MqttReconnectPolicy _retryPolicy = MqttReconnectPolicy.Exponential(
        interval,
        interval > MaximumRetryDelay ? interval : MaximumRetryDelay,
        0);

    /// <summary>Observes the readings. Each subscription polls independently and reads one value at a time.</summary>
    /// <returns>The readings.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<TData> Observe() => Signal.Create<TData>(observer =>
    {
        var stopping = new CancellingDisposable();
        var connection = new SwapDisposable();
        _ = RunAsync(observer, connection, stopping.Token);
        return new MultipleDisposable(stopping, connection);
    });

    /// <summary>Reads until cancellation and subscribes to the master sequence again after each failure.</summary>
    /// <param name="observer">Receives the readings.</param>
    /// <param name="lifetime">Releases the current subscription to the master sequence.</param>
    /// <param name="cancellationToken">Ends the loop.</param>
    /// <returns>A task that completes when the loop ends.</returns>
    private async Task RunAsync(IObserver<TData> observer, SwapDisposable lifetime, CancellationToken cancellationToken)
    {
        TMaster? master = null;
        var failures = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var connection = new ModbusMasterConnection<TMaster>(modbus, master);
            lifetime.Disposable = connection;
            try
            {
                while (true)
                {
                    await ReadAsync(connection, observer, cancellationToken).ConfigureAwait(false);
                    failures = 0;
                }
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                failures++;
                master = connection.Current;
                _errors.Report(error);
            }

            // Nothing is subscribed while waiting, so that a shared sequence can replace a master it owns.
            lifetime.Disposable = null;
            await Task.Delay(_retryPolicy.GetDelay(failures), timeProvider, cancellationToken)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>Reads once, delivers the reading and waits for the rest of the interval.</summary>
    /// <param name="connection">Provides the current master.</param>
    /// <param name="observer">Receives the reading.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>A task that completes when the next read is due.</returns>
    private async Task ReadAsync(
        ModbusMasterConnection<TMaster> connection,
        IObserver<TData> observer,
        CancellationToken cancellationToken)
    {
        var master = await connection.WaitAsync(cancellationToken).ConfigureAwait(false);
        var started = timeProvider.GetTimestamp();
        var reading = await readAsync(master).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        observer.OnNext(reading);
        var remaining = interval - timeProvider.GetElapsedTime(started);
        await Task.Delay(remaining > MinimumDelay ? remaining : MinimumDelay, timeProvider, cancellationToken)
            .ConfigureAwait(false);
    }
}
