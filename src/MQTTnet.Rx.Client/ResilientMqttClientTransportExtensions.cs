// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using ReactiveUI.Primitives.Async;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides operations and events of the transport below a resilient MQTT client.</summary>
/// <remarks>The operations bypass the queue. They fail when the client is not connected.</remarks>
public static class ResilientMqttClientTransportExtensions
{
    /// <summary>Provides the transport operations and events of a resilient client.</summary>
    /// <param name="client">The resilient MQTT client.</param>
    extension(IResilientMqttClient client)
    {
        /// <summary>Observes connection attempts before they start.</summary>
        /// <returns>The connection attempts.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientConnectingEventArgs> Connecting() => client.InternalClient.Connecting();

        /// <summary>Observes connection attempts before they start through an asynchronous observable.</summary>
        /// <returns>The connection attempts. The client waits for each observer.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientConnectingEventArgs> ObserveConnecting() => client.InternalClient.ObserveConnecting();

        /// <summary>Observes the bytes of every sent and received packet.</summary>
        /// <returns>The packets.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<InspectMqttPacketEventArgs> InspectPacket() => client.InternalClient.InspectPacket();

        /// <summary>Observes the bytes of every sent and received packet through an asynchronous observable.</summary>
        /// <returns>The packets.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<InspectMqttPacketEventArgs> ObserveInspectPacket() => client.InternalClient.ObserveInspectPacket();

        /// <summary>Publishes a message without the queue when subscribed.</summary>
        /// <param name="message">The message.</param>
        /// <returns>A cold operation that returns the answer of the server.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> Publish(MqttApplicationMessage message) => client.InternalClient.Publish(message);

        /// <summary>Publishes a fluently configured message without the queue when subscribed.</summary>
        /// <param name="configure">Configures the message.</param>
        /// <returns>A cold operation that returns the answer of the server.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> Publish(Action<MqttApplicationMessageBuilder> configure) =>
            client.InternalClient.Publish(configure);

        /// <summary>Publishes a message without the queue through an asynchronous observable.</summary>
        /// <param name="message">The message.</param>
        /// <returns>A cold asynchronous operation that returns the answer of the server.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> ObservePublish(MqttApplicationMessage message) =>
            client.InternalClient.ObservePublish(message);

        /// <summary>Publishes a fluently configured message without the queue through an asynchronous observable.</summary>
        /// <param name="configure">Configures the message.</param>
        /// <returns>A cold asynchronous operation that returns the answer of the server.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> ObservePublish(Action<MqttApplicationMessageBuilder> configure) =>
            client.InternalClient.ObservePublish(configure);

        /// <summary>Sends MQTT 5 enhanced authentication data when subscribed.</summary>
        /// <param name="data">The authentication data.</param>
        /// <returns>A cold send operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> SendEnhancedAuthenticationExchangeData(MqttEnhancedAuthenticationExchangeData data) =>
            client.InternalClient.SendEnhancedAuthenticationExchangeData(data);

        /// <summary>Sends MQTT 5 enhanced authentication data through an asynchronous observable.</summary>
        /// <param name="data">The authentication data.</param>
        /// <returns>A cold asynchronous send operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveSendEnhancedAuthenticationExchangeData(MqttEnhancedAuthenticationExchangeData data) =>
            client.InternalClient.ObserveSendEnhancedAuthenticationExchangeData(data);
    }
}
