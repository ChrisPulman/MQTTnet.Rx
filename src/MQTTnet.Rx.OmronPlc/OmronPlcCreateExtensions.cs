// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.OmronPlc.Reactive;
#else
namespace MQTTnet.Rx.OmronPlc;
#endif

/// <summary>Provides typed MQTT publishing and subscription helpers for Omron PLC tags.</summary>
/// <remarks>
/// The helpers depend on <see cref="IOmronPlcRx"/> so production drivers and the deterministic
/// <see cref="OmronPlcSimulator"/> can be supplied without changing the MQTT integration.
/// Register each tag with the PLC before using its matching <see cref="LogicalTagKey{T}"/>.
/// </remarks>
public static class OmronPlcCreateExtensions
{
    /// <summary>Formats a typed PLC value as an invariant MQTT string payload.</summary>
    /// <typeparam name="T">The PLC value type.</typeparam>
    /// <param name="value">The PLC value.</param>
    /// <returns>The invariant string payload, or an empty string for a null value.</returns>
    internal static string ToPayload<T>(T? value) =>
        Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>Provides typed Omron tag helpers for raw MQTT clients.</summary>
    /// <param name="client">The raw MQTT client sequence.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Publishes each observed value of a typed Omron PLC tag.</summary>
        /// <typeparam name="T">The registered PLC tag value type.</typeparam>
        /// <param name="topic">The MQTT topic that receives tag values.</param>
        /// <param name="tag">The typed logical key of the registered Omron tag.</param>
        /// <param name="plc">
        /// The Omron PLC facade; an <see cref="OmronPlcSimulator"/> may be supplied for tests.
        /// </param>
        /// <returns>A sequence containing the result of each MQTT publish operation.</returns>
        public IObservable<MqttClientPublishResult> PublishOmronPlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc)
        {
            Validate(client, topic, tag, plc);

            return client.PublishMessage(CreateMessages(topic, tag, plc));
        }

        /// <summary>Writes MQTT payloads to a typed Omron PLC tag.</summary>
        /// <typeparam name="T">The registered PLC tag value type.</typeparam>
        /// <param name="topic">The MQTT topic whose payloads are written to the PLC.</param>
        /// <param name="tag">The typed logical key of the registered Omron tag.</param>
        /// <param name="plc">
        /// The Omron PLC facade; an <see cref="OmronPlcSimulator"/> may be supplied for tests.
        /// </param>
        /// <param name="payloadFactory">Converts an MQTT string payload to the PLC value type.</param>
        /// <returns>A disposable subscription that owns the MQTT-to-PLC write flow.</returns>
        /// <remarks>
        /// Each value waits for the PLC write to complete. Dispose the returned subscription to stop the flow.
        /// A payload that cannot be converted or written is reported to the trace listeners and the next payload is processed.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeOmronPlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc,
            Func<string, T> payloadFactory) =>
            client.SubscribeOmronPlcTag(topic, tag, plc, payloadFactory, null);

        /// <summary>Writes MQTT payloads to a typed Omron PLC tag and reports failures to a callback.</summary>
        /// <typeparam name="T">The registered PLC tag value type.</typeparam>
        /// <param name="topic">The MQTT topic whose payloads are written to the PLC.</param>
        /// <param name="tag">The typed logical key of the registered Omron tag.</param>
        /// <param name="plc">
        /// The Omron PLC facade; an <see cref="OmronPlcSimulator"/> may be supplied for tests.
        /// </param>
        /// <param name="payloadFactory">Converts an MQTT string payload to the PLC value type.</param>
        /// <param name="onError">
        /// Receives subscription, conversion, and write failures, or <see langword="null"/> to write them to the trace listeners.
        /// </param>
        /// <returns>A disposable subscription that owns the MQTT-to-PLC write flow.</returns>
        /// <remarks>
        /// Each value waits for the PLC write to complete. Dispose the returned subscription to stop the flow.
        /// A payload that cannot be converted or written is reported and the next payload is processed.
        /// </remarks>
        public IDisposable SubscribeOmronPlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            Validate(client, topic, tag, plc);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic)
                .Subscribe(new OmronWriteObserver<T>(plc, tag, payloadFactory, onError));
        }
    }

    /// <summary>Provides typed Omron tag helpers for resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client sequence.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Publishes each observed value of a typed Omron PLC tag.</summary>
        /// <typeparam name="T">The registered PLC tag value type.</typeparam>
        /// <param name="topic">The MQTT topic that receives tag values.</param>
        /// <param name="tag">The typed logical key of the registered Omron tag.</param>
        /// <param name="plc">
        /// The Omron PLC facade; an <see cref="OmronPlcSimulator"/> may be supplied for tests.
        /// </param>
        /// <returns>A sequence containing the result of each resilient MQTT publish operation.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishOmronPlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc)
        {
            Validate(client, topic, tag, plc);

            return client.PublishMessage(CreateMessages(topic, tag, plc));
        }

        /// <summary>Writes MQTT payloads to a typed Omron PLC tag.</summary>
        /// <typeparam name="T">The registered PLC tag value type.</typeparam>
        /// <param name="topic">The MQTT topic whose payloads are written to the PLC.</param>
        /// <param name="tag">The typed logical key of the registered Omron tag.</param>
        /// <param name="plc">
        /// The Omron PLC facade; an <see cref="OmronPlcSimulator"/> may be supplied for tests.
        /// </param>
        /// <param name="payloadFactory">Converts an MQTT string payload to the PLC value type.</param>
        /// <returns>A disposable subscription that owns the MQTT-to-PLC write flow.</returns>
        /// <remarks>
        /// Each value waits for the PLC write to complete. Dispose the returned subscription to stop the flow.
        /// A payload that cannot be converted or written is reported to the trace listeners and the next payload is processed.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeOmronPlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc,
            Func<string, T> payloadFactory) =>
            client.SubscribeOmronPlcTag(topic, tag, plc, payloadFactory, null);

        /// <summary>Writes MQTT payloads to a typed Omron PLC tag and reports failures to a callback.</summary>
        /// <typeparam name="T">The registered PLC tag value type.</typeparam>
        /// <param name="topic">The MQTT topic whose payloads are written to the PLC.</param>
        /// <param name="tag">The typed logical key of the registered Omron tag.</param>
        /// <param name="plc">
        /// The Omron PLC facade; an <see cref="OmronPlcSimulator"/> may be supplied for tests.
        /// </param>
        /// <param name="payloadFactory">Converts an MQTT string payload to the PLC value type.</param>
        /// <param name="onError">
        /// Receives subscription, conversion, and write failures, or <see langword="null"/> to write them to the trace listeners.
        /// </param>
        /// <returns>A disposable subscription that owns the MQTT-to-PLC write flow.</returns>
        /// <remarks>
        /// Each value waits for the PLC write to complete. Dispose the returned subscription to stop the flow.
        /// A payload that cannot be converted or written is reported and the next payload is processed.
        /// </remarks>
        public IDisposable SubscribeOmronPlcTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            Validate(client, topic, tag, plc);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic)
                .Subscribe(new OmronWriteObserver<T>(plc, tag, payloadFactory, onError));
        }
    }

    /// <summary>Observes a tag and creates one MQTT message for each value of the requested type.</summary>
    /// <typeparam name="T">The registered PLC tag value type.</typeparam>
    /// <param name="topic">The MQTT topic that receives tag values.</param>
    /// <param name="tag">The typed logical key of the registered Omron tag.</param>
    /// <param name="plc">The PLC facade.</param>
    /// <returns>The messages to publish.</returns>
    /// <remarks>The tag is observed untyped, so a value that cannot be converted fails on its own.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(string Topic, string Payload)> CreateMessages<T>(
        string topic,
        LogicalTagKey<T> tag,
        IOmronPlcRx plc) =>
        OmronBridgeMessages.Create(
            plc.Observe(new LogicalTagKey<object>(tag.Name)),
            topic,
            static value => ToPayload(ConvertValue<T>(value)));

    /// <summary>Converts an observed value to the requested type.</summary>
    /// <typeparam name="T">The requested value type.</typeparam>
    /// <param name="value">The observed value.</param>
    /// <returns>The typed value, or the default value when nothing was read yet.</returns>
    private static T? ConvertValue<T>(object? value) => value switch
    {
        null => default,
        T typed => typed,
        _ => (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture),
    };

    /// <summary>Validates common publish and subscription arguments.</summary>
    /// <typeparam name="TClient">The observable client value type.</typeparam>
    /// <typeparam name="TValue">The registered PLC tag value type.</typeparam>
    /// <param name="client">The MQTT client sequence.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="tag">The typed tag key.</param>
    /// <param name="plc">The PLC facade.</param>
    private static void Validate<TClient, TValue>(
        IObservable<TClient> client,
        string topic,
        LogicalTagKey<TValue> tag,
        IOmronPlcRx plc)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(tag);
        ArgumentNullException.ThrowIfNull(plc);
    }

    /// <summary>Writes received MQTT payloads to a typed Omron PLC tag.</summary>
    /// <typeparam name="T">The registered PLC tag value type.</typeparam>
    /// <param name="plc">The PLC facade that receives values.</param>
    /// <param name="tag">The typed destination tag.</param>
    /// <param name="payloadFactory">The incoming payload converter.</param>
    /// <param name="onError">The error callback, or <see langword="null"/> to write to the trace listeners.</param>
    internal sealed class OmronWriteObserver<T>(
        IOmronPlcRx plc,
        LogicalTagKey<T> tag,
        Func<string, T> payloadFactory,
        Action<Exception>? onError) : IObserver<MqttApplicationMessageReceivedEventArgs>
    {
        /// <summary>The PLC facade that receives values.</summary>
        private readonly IOmronPlcRx _plc = plc;

        /// <summary>The typed destination tag.</summary>
        private readonly LogicalTagKey<T> _tag = tag;

        /// <summary>The incoming payload converter.</summary>
        private readonly Func<string, T> _payloadFactory = payloadFactory;

        /// <summary>The optional error callback.</summary>
        private readonly Action<Exception>? _onError = onError;

        /// <inheritdoc/>
        public void OnCompleted()
        {
        }

        /// <inheritdoc/>
        public void OnError(Exception error)
        {
            ArgumentNullException.ThrowIfNull(error);
            OmronBridgeDiagnostics.Report(_onError, OmronBridgeDiagnostics.SourceFailure, error);
        }

        /// <inheritdoc/>
        public void OnNext(MqttApplicationMessageReceivedEventArgs value)
        {
            ArgumentNullException.ThrowIfNull(value);
            try
            {
                var typedValue = _payloadFactory(value.ApplicationMessage.ConvertPayloadToString());
                _plc.WriteValueAsync(_tag, typedValue, CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (Exception error)
            {
                OmronBridgeDiagnostics.Report(_onError, OmronBridgeDiagnostics.WriteFailure, error);
            }
        }
    }
}
