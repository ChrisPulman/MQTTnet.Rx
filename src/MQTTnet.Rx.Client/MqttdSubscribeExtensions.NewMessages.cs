// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides topic subscriptions that leave out old messages.</summary>
public static partial class MqttdSubscribeExtensions
{
    /// <summary>Provides subscriptions without old messages for raw client streams.</summary>
    /// <param name="client">The raw MQTT client stream.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Subscribes each client to one MQTT topic and leaves out the messages that arrived before.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <returns>The messages that arrive after the first observer subscribed. Of the messages that arrive before a client is available,
        /// only the latest one of the same topic filter is included.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        /// <remarks><see cref="SubscribeToTopic(IObservable{IMqttClient}, string)"/> first emits the latest message when another
        /// pipeline of the same client already uses the topic filter. Use this method when an old message must not cause an action.
        /// Retained messages are emitted whenever the broker sends them, for example for a new broker subscription or after a reconnect.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic) =>
            client.SubscribeToNewMessages(topic, true);

        /// <summary>Subscribes each client to one MQTT topic without old messages, optionally retrying source or subscription failures.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The messages that arrive after the first observer subscribed. Of the messages that arrive before a client is available,
        /// only the latest one of the same topic filter is included.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic, bool retryOnError) =>
            TopicSubscriptionStream.CreateForNewMessages(
                client,
                TopicSubscriptionRequest.Create(topic, MqttQualityOfServiceLevel.AtMostOnce),
                retryOnError,
                RetrySchedule.Default);
    }

    /// <summary>Provides subscriptions without old messages for resilient client streams.</summary>
    /// <param name="client">The resilient MQTT client stream.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Subscribes each client to one MQTT topic and leaves out the messages that arrived before.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <returns>The messages that arrive after the first observer subscribed. Of the messages that arrive before a client is available,
        /// only the latest one of the same topic filter is included.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        /// <remarks><see cref="SubscribeToTopic(IObservable{IResilientMqttClient}, string)"/> first emits the latest message when another
        /// pipeline of the same client already uses the topic filter. Use this method when an old message must not cause an action.
        /// Retained messages are emitted whenever the broker sends them, for example for a new broker subscription or after a reconnect.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic) =>
            client.SubscribeToNewMessages(topic, true);

        /// <summary>Subscribes each client to one MQTT topic without old messages, optionally retrying source or subscription failures.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The messages that arrive after the first observer subscribed. Of the messages that arrive before a client is available,
        /// only the latest one of the same topic filter is included.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic, bool retryOnError) =>
            TopicSubscriptionStream.CreateForNewMessages(
                client,
                TopicSubscriptionRequest.Create(topic, MqttQualityOfServiceLevel.AtMostOnce),
                retryOnError,
                RetrySchedule.Default);
    }
}
