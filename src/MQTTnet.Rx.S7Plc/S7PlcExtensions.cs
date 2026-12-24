// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.S7Plc.Reactive;
#else
namespace MQTTnet.Rx.S7Plc;
#endif

/// <summary>Provides reactive MQTT bridges for typed S7 PLC tags.</summary>
/// <remarks>
/// The helpers use the S7 driver's <see cref="LogicalTagKey{T}"/> contract so a tag's value type is inferred from
/// the call site. Dispose subscriptions returned by the write helpers to stop the MQTT-to-PLC bridge.
/// </remarks>
public static class S7PlcExtensions
{
    /// <summary>Provides S7 publishing for MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence that publishes observed S7 values.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Publishes each observed S7 tag value to an MQTT topic.</summary>
        /// <typeparam name="T">The S7 tag value type.</typeparam>
        /// <param name="topic">The MQTT topic that receives the tag values.</param>
        /// <param name="tag">The typed S7 tag to observe.</param>
        /// <param name="plc">The S7 PLC connection that supplies tag values.</param>
        /// <returns>An observable sequence containing the result of each MQTT publish operation.</returns>
        public IObservable<MqttClientPublishResult> PublishS7PlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IRxS7 plc)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(
                plc.Observe(tag).Select(
                    payload => (topic, Payload: FormatTagPayload(payload))));
        }

        /// <summary>Writes converted MQTT payloads to an S7 tag.</summary>
        /// <typeparam name="T">The S7 tag value type.</typeparam>
        /// <param name="topic">The MQTT topic whose payloads are written to the S7 tag.</param>
        /// <param name="tag">The typed S7 tag to update.</param>
        /// <param name="plc">The S7 PLC connection that receives the values.</param>
        /// <param name="payloadFactory">Converts each MQTT payload into an S7 tag value.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeS7PlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IRxS7 plc,
            Func<string, T> payloadFactory) =>
            client.SubscribeS7PlcTag(topic, tag, plc, payloadFactory, null);

        /// <summary>Writes converted MQTT payloads to an S7 tag and reports failures.</summary>
        /// <typeparam name="T">The S7 tag value type.</typeparam>
        /// <param name="topic">The MQTT topic whose payloads are written to the S7 tag.</param>
        /// <param name="tag">The typed S7 tag to update.</param>
        /// <param name="plc">The S7 PLC connection that receives the values.</param>
        /// <param name="payloadFactory">Converts each MQTT payload into an S7 tag value.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written. The S7
        /// connection reports a write that the PLC rejects through its own <c>LastError</c> sequence.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        public IDisposable SubscribeS7PlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IRxS7 plc,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(plc);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return BridgeWrites.Subscribe(
                new(onError),
                client.SubscribeToNewMessages(topic),
                message => S7TagWrites.Write(
                    plc,
                    tag.Name,
                    payloadFactory(message.ApplicationMessage.ConvertPayloadToString())));
        }
    }

    /// <summary>Provides S7 publishing for resilient MQTT client sequences.</summary>
    /// <param name="client">The resilient MQTT client sequence that publishes observed S7 values.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Publishes each observed S7 tag value to an MQTT topic.</summary>
        /// <typeparam name="T">The S7 tag value type.</typeparam>
        /// <param name="topic">The MQTT topic that receives the tag values.</param>
        /// <param name="tag">The typed S7 tag to observe.</param>
        /// <param name="plc">The S7 PLC connection that supplies tag values.</param>
        /// <returns>An observable sequence containing the result of each resilient MQTT publish operation.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishS7PlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IRxS7 plc)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(
                plc.Observe(tag).Select(
                    payload => (topic, Payload: FormatTagPayload(payload))));
        }

        /// <summary>Writes converted MQTT payloads to an S7 tag.</summary>
        /// <typeparam name="T">The S7 tag value type.</typeparam>
        /// <param name="topic">The MQTT topic whose payloads are written to the S7 tag.</param>
        /// <param name="tag">The typed S7 tag to update.</param>
        /// <param name="plc">The S7 PLC connection that receives the values.</param>
        /// <param name="payloadFactory">Converts each MQTT payload into an S7 tag value.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeS7PlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IRxS7 plc,
            Func<string, T> payloadFactory) =>
            client.SubscribeS7PlcTag(topic, tag, plc, payloadFactory, null);

        /// <summary>Writes converted MQTT payloads to an S7 tag and reports failures.</summary>
        /// <typeparam name="T">The S7 tag value type.</typeparam>
        /// <param name="topic">The MQTT topic whose payloads are written to the S7 tag.</param>
        /// <param name="tag">The typed S7 tag to update.</param>
        /// <param name="plc">The S7 PLC connection that receives the values.</param>
        /// <param name="payloadFactory">Converts each MQTT payload into an S7 tag value.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written. The S7
        /// connection reports a write that the PLC rejects through its own <c>LastError</c> sequence.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        public IDisposable SubscribeS7PlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IRxS7 plc,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(plc);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return BridgeWrites.Subscribe(
                new(onError),
                client.SubscribeToNewMessages(topic),
                message => S7TagWrites.Write(
                    plc,
                    tag.Name,
                    payloadFactory(message.ApplicationMessage.ConvertPayloadToString())));
        }
    }

    /// <summary>Formats an observed S7 tag value for MQTT publishing.</summary>
    /// <typeparam name="T">The S7 tag value type.</typeparam>
    /// <param name="payload">The observed payload.</param>
    /// <returns>The culture-invariant text, or an empty string when there is no value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatTagPayload<T>(T? payload) =>
        Convert.ToString(payload, CultureInfo.InvariantCulture) ?? string.Empty;
}
