// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
using ModbusMasterState = (bool Connected, System.Exception? Error, IoT.Driver.ModbusRx.Reactive.Device.ModbusIpMaster? Master);
#else
using ModbusMasterState = (bool Connected, System.Exception? Error, IoT.Driver.ModbusRx.Device.ModbusIpMaster? Master);
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Provides reactive MQTT extensions for Modbus reads and writes.</summary>
public static partial class CreateExtensions
{
    /// <summary>Polls registers and converts each reading to a JSON payload.</summary>
    /// <param name="modbus">The Modbus master state sequence.</param>
    /// <param name="topic">The MQTT topic of the payloads.</param>
    /// <param name="readAsync">Reads the registers once through the current master.</param>
    /// <param name="interval">The polling interval in milliseconds.</param>
    /// <returns>The topics and payloads to publish.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(string Topic, string Payload)> PollPayloads(
        IObservable<ModbusMasterState> modbus,
        string topic,
        Func<ModbusIpMaster, Task<ushort[]>> readAsync,
        double interval) =>
        PollPayloads(modbus, topic, readAsync, interval, ModbusValueJson.Serialize);

    /// <summary>Polls coils and converts each reading to a JSON payload.</summary>
    /// <param name="modbus">The Modbus master state sequence.</param>
    /// <param name="topic">The MQTT topic of the payloads.</param>
    /// <param name="readAsync">Reads the coils once through the current master.</param>
    /// <param name="interval">The polling interval in milliseconds.</param>
    /// <returns>The topics and payloads to publish.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(string Topic, string Payload)> PollPayloads(
        IObservable<ModbusMasterState> modbus,
        string topic,
        Func<ModbusIpMaster, Task<bool[]>> readAsync,
        double interval) =>
        PollPayloads(modbus, topic, readAsync, interval, ModbusValueJson.Serialize);

    /// <summary>Polls Modbus values and converts each reading to a JSON payload.</summary>
    /// <typeparam name="TValues">The type of one reading.</typeparam>
    /// <param name="modbus">The Modbus master state sequence.</param>
    /// <param name="topic">The MQTT topic of the payloads.</param>
    /// <param name="readAsync">Reads once through the current master.</param>
    /// <param name="interval">The polling interval in milliseconds.</param>
    /// <param name="serialize">Converts one reading to JSON.</param>
    /// <returns>The topics and payloads to publish.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(string Topic, string Payload)> PollPayloads<TValues>(
        IObservable<ModbusMasterState> modbus,
        string topic,
        Func<ModbusIpMaster, Task<TValues>> readAsync,
        double interval,
        Func<TValues, string> serialize) =>
        new ModbusPoller<ModbusIpMaster, TValues>(
                modbus,
                readAsync,
                TimeSpan.FromMilliseconds(Math.Max(interval, MinimumInterval)),
                null,
                TimeProvider.System)
            .Observe()
            .Select(values => (topic, serialize(values)));

    /// <summary>Writes each message synchronously.</summary>
    /// <typeparam name="T">The parsed value type.</typeparam>
    /// <param name="messages">The received messages.</param>
    /// <param name="payloads">Parses and writes one payload. The subscription owns it.</param>
    /// <param name="writer">Writes a value through the current Modbus master.</param>
    /// <param name="onError">Receives failures, or <see langword="null"/> to trace them.</param>
    /// <returns>A disposable that ends both subscriptions.</returns>
    private static MultipleDisposable WritePayloads<T>(
        IObservable<MqttApplicationMessageReceivedEventArgs> messages,
        ModbusPayloadWriter<T> payloads,
        Action<ModbusIpMaster, T> writer,
        Action<Exception>? onError)
    {
        var subscription = BridgeWrites.Subscribe(
            new(onError),
            messages,
            message => payloads.Write(message.ApplicationMessage.ConvertPayloadToString(), writer));
        return new(subscription, payloads);
    }

    /// <summary>Writes one message after the other asynchronously.</summary>
    /// <typeparam name="T">The parsed value type.</typeparam>
    /// <param name="messages">The received messages.</param>
    /// <param name="payloads">Parses and writes one payload. The subscription owns it.</param>
    /// <param name="writerAsync">Writes a value through the current Modbus master.</param>
    /// <param name="onError">Receives failures, or <see langword="null"/> to trace them.</param>
    /// <returns>A disposable that ends both subscriptions.</returns>
    private static MultipleDisposable WritePayloadsInOrder<T>(
        IObservable<MqttApplicationMessageReceivedEventArgs> messages,
        ModbusPayloadWriter<T> payloads,
        Func<ModbusIpMaster, T, Task> writerAsync,
        Action<Exception>? onError)
    {
        var errors = new BridgeErrorReporter(onError);
        var subscription = messages
            .Select(static message => message.ApplicationMessage.ConvertPayloadToString())
            .Select(payload => Signal.FromAsync(async () =>
            {
                try
                {
                    await payloads.WriteAsync(payload, writerAsync).ConfigureAwait(false);
                    return true;
                }
                catch (Exception error)
                {
                    errors.Report(error);
                    return false;
                }
            }))
            .Concat()
            .Subscribe(Witness.Create<bool>(static _ => { }, errors.Report));
        return new(subscription, payloads);
    }
}
