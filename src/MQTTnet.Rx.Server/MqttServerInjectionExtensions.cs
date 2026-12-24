// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Publishes messages from inside a broker.</summary>
public static class MqttServerInjectionExtensions
{
    /// <summary>Provides message injection for an MQTT server.</summary>
    /// <param name="server">The running server.</param>
    extension(MqttServer server)
    {
        /// <summary>Injects a text message with quality of service level 0 when subscribed.</summary>
        /// <param name="topic">The message topic.</param>
        /// <param name="payload">The text payload, or <see langword="null"/> for an empty payload.</param>
        /// <returns>A cold injection operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxVoid> InjectApplicationMessageOperation(string topic, string? payload) =>
            server.InjectApplicationMessageOperation(topic, payload, MqttQualityOfServiceLevel.AtMostOnce, false);

        /// <summary>Injects a text message when subscribed.</summary>
        /// <param name="topic">The message topic.</param>
        /// <param name="payload">The text payload, or <see langword="null"/> for an empty payload.</param>
        /// <param name="qualityOfServiceLevel">The quality of service level.</param>
        /// <param name="retain">Whether the broker keeps the message for later subscribers.</param>
        /// <returns>A cold injection operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxVoid> InjectApplicationMessageOperation(
            string topic,
            string? payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel,
            bool retain) =>
            server.InjectApplicationMessageOperation(CreateMessage(topic, payload, qualityOfServiceLevel, retain));

        /// <summary>Injects a text message with quality of service level 0 through an asynchronous observable.</summary>
        /// <param name="topic">The message topic.</param>
        /// <param name="payload">The text payload, or <see langword="null"/> for an empty payload.</param>
        /// <returns>A cold asynchronous injection operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxVoid> ObserveInjectApplicationMessage(string topic, string? payload) =>
            server.ObserveInjectApplicationMessage(topic, payload, MqttQualityOfServiceLevel.AtMostOnce, false);

        /// <summary>Injects a text message through an asynchronous observable.</summary>
        /// <param name="topic">The message topic.</param>
        /// <param name="payload">The text payload, or <see langword="null"/> for an empty payload.</param>
        /// <param name="qualityOfServiceLevel">The quality of service level.</param>
        /// <param name="retain">Whether the broker keeps the message for later subscribers.</param>
        /// <returns>A cold asynchronous injection operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxVoid> ObserveInjectApplicationMessage(
            string topic,
            string? payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel,
            bool retain) =>
            server.ObserveInjectApplicationMessage(CreateMessage(topic, payload, qualityOfServiceLevel, retain));

        /// <summary>Injects every message of a sequence in order.</summary>
        /// <param name="messages">The messages.</param>
        /// <returns>A cold sequence that emits after every injected message and ends with the first failure.</returns>
        public IObservable<RxVoid> InjectApplicationMessages(IObservable<MqttApplicationMessage> messages)
        {
            ArgumentNullException.ThrowIfNull(messages);
            return server.InjectApplicationMessages(
                messages.Select(static message => new InjectedMqttApplicationMessage(message)));
        }

        /// <summary>Injects every message of a sequence in order.</summary>
        /// <param name="messages">The messages with the identity of their sender.</param>
        /// <returns>A cold sequence that emits after every injected message and ends with the first failure.</returns>
        public IObservable<RxVoid> InjectApplicationMessages(IObservable<InjectedMqttApplicationMessage> messages)
        {
            ArgumentNullException.ThrowIfNull(messages);
            return messages.Select(server.InjectApplicationMessageOperation).Concat();
        }

        /// <summary>Injects every message of an asynchronous sequence in order.</summary>
        /// <param name="messages">The messages.</param>
        /// <returns>
        /// A cold asynchronous sequence that emits after every injected message and ends with the first failure.
        /// </returns>
        public IObservableAsync<RxVoid> ObserveInjectApplicationMessages(IObservableAsync<MqttApplicationMessage> messages)
        {
            ArgumentNullException.ThrowIfNull(messages);
            return server.ObserveInjectApplicationMessages(
                messages.Select(static message => new InjectedMqttApplicationMessage(message)));
        }

        /// <summary>Injects every message of an asynchronous sequence in order.</summary>
        /// <param name="messages">The messages with the identity of their sender.</param>
        /// <returns>
        /// A cold asynchronous sequence that emits after every injected message and ends with the first failure.
        /// </returns>
        public IObservableAsync<RxVoid> ObserveInjectApplicationMessages(
            IObservableAsync<InjectedMqttApplicationMessage> messages)
        {
            ArgumentNullException.ThrowIfNull(messages);
            return messages.Select(server.ObserveInjectApplicationMessage).Concat();
        }
    }

    /// <summary>Creates an injected text message.</summary>
    /// <param name="topic">The message topic.</param>
    /// <param name="payload">The text payload, or <see langword="null"/> for an empty payload.</param>
    /// <param name="qualityOfServiceLevel">The quality of service level.</param>
    /// <param name="retain">Whether the broker keeps the message for later subscribers.</param>
    /// <returns>The injected message.</returns>
    private static InjectedMqttApplicationMessage CreateMessage(
        string topic,
        string? payload,
        MqttQualityOfServiceLevel qualityOfServiceLevel,
        bool retain)
    {
        ArgumentException.ThrowIfNullOrEmpty(topic);
        return new(new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithQualityOfServiceLevel(qualityOfServiceLevel)
            .WithRetainFlag(retain)
            .Build());
    }
}
