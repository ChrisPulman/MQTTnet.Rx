// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Async;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides asynchronous topic subscriptions that leave out old messages.</summary>
public static partial class ObservableAsyncBridgeExtensions
{
    /// <summary>Provides subscriptions without old messages for asynchronous raw client streams.</summary>
    /// <param name="client">The asynchronous raw MQTT client stream.</param>
    extension(IObservableAsync<IMqttClient> client)
    {
        /// <summary>Subscribes each client to one MQTT topic and leaves out the messages that arrived before.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <returns>The messages that arrive after the first observer subscribed. Of the messages that arrive before a client is available,
        /// only the latest one of the same topic filter is included.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic) =>
            client.SubscribeToNewMessages(topic, true);

        /// <summary>Subscribes each client to one MQTT topic without old messages, optionally retrying source or subscription failures.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The messages that arrive after the first observer subscribed. Of the messages that arrive before a client is available,
        /// only the latest one of the same topic filter is included.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic, bool retryOnError)
        {
            ArgumentNullException.ThrowIfNull(client);
            return client.ToObservable().SubscribeToNewMessages(topic, retryOnError).ToSignal();
        }
    }

    /// <summary>Provides subscriptions without old messages for asynchronous resilient client streams.</summary>
    /// <param name="client">The asynchronous resilient MQTT client stream.</param>
    extension(IObservableAsync<IResilientMqttClient> client)
    {
        /// <summary>Subscribes each client to one MQTT topic and leaves out the messages that arrived before.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <returns>The messages that arrive after the first observer subscribed. Of the messages that arrive before a client is available,
        /// only the latest one of the same topic filter is included.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic) =>
            client.SubscribeToNewMessages(topic, true);

        /// <summary>Subscribes each client to one MQTT topic without old messages, optionally retrying source or subscription failures.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The messages that arrive after the first observer subscribed. Of the messages that arrive before a client is available,
        /// only the latest one of the same topic filter is included.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic, bool retryOnError)
        {
            ArgumentNullException.ThrowIfNull(client);
            return client.ToObservable().SubscribeToNewMessages(topic, retryOnError).ToSignal();
        }
    }
}
