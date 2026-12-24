// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Reads any Modbus values repeatedly without disposing the master that provides them.</summary>
public static class ModbusPollingExtensions
{
    /// <summary>Extends a Modbus master state sequence with polling.</summary>
    /// <typeparam name="TMaster">The master type, such as an IP or serial master.</typeparam>
    /// <param name="modbus">The Modbus master state sequence.</param>
    extension<TMaster>(IObservable<(bool Connected, Exception? Error, TMaster? Master)> modbus)
        where TMaster : class, IModbusMaster
    {
        /// <summary>Reads repeatedly while a master is connected and traces read failures.</summary>
        /// <typeparam name="TData">The type of one reading.</typeparam>
        /// <param name="readAsync">Reads once through the current master.</param>
        /// <param name="interval">The time between the start of two reads.</param>
        /// <returns>The readings. Polling continues after a failed read.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<TData> Poll<TData>(Func<TMaster, Task<TData>> readAsync, TimeSpan interval) =>
            modbus.Poll(readAsync, interval, null);

        /// <summary>Reads repeatedly while a master is connected and reports read failures.</summary>
        /// <typeparam name="TData">The type of one reading.</typeparam>
        /// <param name="readAsync">Reads once through the current master.</param>
        /// <param name="interval">The time between the start of two reads.</param>
        /// <param name="onError">Receives read failures, or <see langword="null"/> to trace them.</param>
        /// <returns>The readings. Polling continues after a failed read.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        /// <remarks>
        /// The bridge never disposes the master. After a failed read it waits with an increasing delay and subscribes to
        /// <paramref name="modbus"/> again, so a sequence that owns its master can create a new one.
        /// </remarks>
        public IObservable<TData> Poll<TData>(
            Func<TMaster, Task<TData>> readAsync,
            TimeSpan interval,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(modbus);
            ArgumentNullException.ThrowIfNull(readAsync);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
            return new ModbusPoller<TMaster, TData>(modbus, readAsync, interval, onError, TimeProvider.System).Observe();
        }
    }

    /// <summary>Extends an asynchronous Modbus master state sequence with polling.</summary>
    /// <typeparam name="TMaster">The master type, such as an IP or serial master.</typeparam>
    /// <param name="modbus">The asynchronous Modbus master state sequence.</param>
    extension<TMaster>(IObservableAsync<(bool Connected, Exception? Error, TMaster? Master)> modbus)
        where TMaster : class, IModbusMaster
    {
        /// <summary>Reads repeatedly while a master is connected and traces read failures.</summary>
        /// <typeparam name="TData">The type of one reading.</typeparam>
        /// <param name="readAsync">Reads once through the current master.</param>
        /// <param name="interval">The time between the start of two reads.</param>
        /// <returns>The readings. Polling continues after a failed read.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<TData> Poll<TData>(Func<TMaster, Task<TData>> readAsync, TimeSpan interval) =>
            modbus.Poll(readAsync, interval, null);

        /// <summary>Reads repeatedly while a master is connected and reports read failures.</summary>
        /// <typeparam name="TData">The type of one reading.</typeparam>
        /// <param name="readAsync">Reads once through the current master.</param>
        /// <param name="interval">The time between the start of two reads.</param>
        /// <param name="onError">Receives read failures, or <see langword="null"/> to trace them.</param>
        /// <returns>The readings. Polling continues after a failed read.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        public IObservableAsync<TData> Poll<TData>(
            Func<TMaster, Task<TData>> readAsync,
            TimeSpan interval,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(modbus);
            return modbus.ToObservable().Poll(readAsync, interval, onError).ToMqttAsyncSignal();
        }
    }
}
