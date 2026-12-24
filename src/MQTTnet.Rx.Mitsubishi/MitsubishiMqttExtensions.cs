// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Mitsubishi.Reactive;
#else
namespace MQTTnet.Rx.Mitsubishi;
#endif

/// <summary>Provides an MQTT bridge for typed logical tags exposed by a Mitsubishi MELSEC client.</summary>
public static class MitsubishiMqttExtensions
{
    /// <summary>Provides synchronous-observable Mitsubishi logical-tag bridge operations.</summary>
    /// <param name="client">The connected MQTT clients used by the bridge.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Publishes each observed Mitsubishi logical-tag value to an MQTT topic.</summary>
        /// <typeparam name="T">The logical-tag value type.</typeparam>
        /// <param name="topic">The MQTT topic that receives the formatted values.</param>
        /// <param name="tag">The typed logical tag to observe.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client that supplies values.</param>
        /// <param name="payloadFormatter">Converts each tag value to an MQTT string payload. A value it rejects and a value
        /// the PLC did not deliver are written to the trace listeners and are not published.</param>
        /// <returns>An observable sequence containing the result of each MQTT publish operation.</returns>
        /// <remarks>
        /// The logical-tag client may be backed by a live transport or by
        /// <see cref="MitsubishiSimulatorTransport"/>. Subscribe to the returned observable to start the bridge and
        /// dispose
        /// that subscription to stop it.
        /// </remarks>
        public IObservable<MqttClientPublishResult> PublishMitsubishiTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            MitsubishiLogicalTagClient logicalTags,
            Func<T, string> payloadFormatter)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(logicalTags);
            ArgumentNullException.ThrowIfNull(payloadFormatter);

            return client.PublishMessage(CreateMessages(topic, tag, logicalTags, payloadFormatter));
        }

        /// <summary>Subscribes to an MQTT topic and writes each parsed payload to a Mitsubishi logical tag.</summary>
        /// <typeparam name="T">The logical-tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tag">The typed logical tag to write.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client that performs writes.</param>
        /// <param name="payloadParser">Converts each MQTT string payload to a logical-tag value.</param>
        /// <param name="onError">Receives source, conversion, and logical-tag write failures, or
        /// <see langword="null"/> to write them to the trace listeners.</param>
        /// <param name="cancellationToken">A token that cancels queued and in-flight logical-tag writes.</param>
        /// <returns>A disposable subscription that deterministically tears down the bridge.</returns>
        /// <remarks>
        /// Writes are serialized in receive order. Disposing the returned value removes the MQTT subscription, cancels
        /// queued writes, and prevents later messages from reaching either a live PLC or a simulator-backed client.
        /// Expected logical-tag failures are reported through <paramref name="onError"/> as
        /// <see cref="InvalidOperationException"/> instances.
        /// </remarks>
        public IDisposable SubscribeMitsubishiTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            MitsubishiLogicalTagClient logicalTags,
            Func<string, T> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(logicalTags);
            ArgumentNullException.ThrowIfNull(payloadParser);

            var observer = new MitsubishiTagWriteObserver<T>(
                tag,
                logicalTags,
                payloadParser,
                onError,
                cancellationToken);
            observer.Attach(client.SubscribeToNewMessages(topic).Subscribe(observer));
            return observer;
        }
    }

    /// <summary>Provides synchronous-observable Mitsubishi logical-tag bridge operations.</summary>
    /// <param name="client">The resilient MQTT clients used by the bridge.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Publishes each observed Mitsubishi logical-tag value through a resilient MQTT client.</summary>
        /// <typeparam name="T">The logical-tag value type.</typeparam>
        /// <param name="topic">The MQTT topic that receives the formatted values.</param>
        /// <param name="tag">The typed logical tag to observe.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client that supplies values.</param>
        /// <param name="payloadFormatter">Converts each tag value to an MQTT string payload. A value it rejects and a value
        /// the PLC did not deliver are written to the trace listeners and are not published.</param>
        /// <returns>An observable sequence containing each resilient MQTT publish result.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishMitsubishiTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            MitsubishiLogicalTagClient logicalTags,
            Func<T, string> payloadFormatter)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(logicalTags);
            ArgumentNullException.ThrowIfNull(payloadFormatter);

            return client.PublishMessage(CreateMessages(topic, tag, logicalTags, payloadFormatter));
        }

        /// <summary>Subscribes through a resilient MQTT client and writes payloads to a Mitsubishi logical tag.</summary>
        /// <typeparam name="T">The logical-tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tag">The typed logical tag to write.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client that performs writes.</param>
        /// <param name="payloadParser">Converts each MQTT string payload to a logical-tag value.</param>
        /// <param name="onError">Receives source, conversion, and logical-tag write failures, or
        /// <see langword="null"/> to write them to the trace listeners.</param>
        /// <param name="cancellationToken">A token that cancels queued and in-flight logical-tag writes.</param>
        /// <returns>A disposable subscription that deterministically tears down the bridge.</returns>
        public IDisposable SubscribeMitsubishiTag<T>(
            string topic,
            LogicalTagKey<T> tag,
            MitsubishiLogicalTagClient logicalTags,
            Func<string, T> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(logicalTags);
            ArgumentNullException.ThrowIfNull(payloadParser);

            var observer = new MitsubishiTagWriteObserver<T>(
                tag,
                logicalTags,
                payloadParser,
                onError,
                cancellationToken);
            observer.Attach(client.SubscribeToNewMessages(topic).Subscribe(observer));
            return observer;
        }
    }

    /// <summary>Observes a logical tag and creates one MQTT message for each value of the requested type.</summary>
    /// <typeparam name="T">The logical-tag value type.</typeparam>
    /// <param name="topic">The MQTT topic that receives the formatted values.</param>
    /// <param name="tag">The typed logical tag to observe.</param>
    /// <param name="logicalTags">The Mitsubishi logical-tag client that supplies values.</param>
    /// <param name="payloadFormatter">Converts each tag value to an MQTT string payload.</param>
    /// <returns>The messages to publish.</returns>
    /// <remarks>The tag is observed untyped, so a failed read or an unexpected value type fails on its own.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(string Topic, string Payload)> CreateMessages<T>(
        string topic,
        LogicalTagKey<T> tag,
        MitsubishiLogicalTagClient logicalTags,
        Func<T, string> payloadFormatter) =>
        MitsubishiBridgeMessages.Create(
            logicalTags.Observe(tag.Name),
            topic,
            value => payloadFormatter(MitsubishiTagValueConverter.Require(value.Value, tag)));
}
