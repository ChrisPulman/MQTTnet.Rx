// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides observable projections of MQTT client events.</summary>
public static class MqttClientExtensions
{
    /// <summary>Provides observable projections for an MQTT client.</summary>
    /// <param name="client">The MQTT client whose events are observed.</param>
    extension(IMqttClient client)
    {
        /// <summary>Observes received application messages.</summary>
        /// <returns>An observable sequence of received application messages.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessageReceivedEventArgs> ApplicationMessageReceived() =>
            CreateObservable.FromAsyncEvent<MqttApplicationMessageReceivedEventArgs>(
                handler => client.ApplicationMessageReceivedAsync += handler,
                handler => client.ApplicationMessageReceivedAsync -= handler);

        /// <summary>Observes received application messages asynchronously.</summary>
        /// <returns>An asynchronous observable sequence of received application messages.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> ObserveApplicationMessageReceived() =>
            CreateObservable.FromAsyncEventSignal<MqttApplicationMessageReceivedEventArgs>(
                handler => client.ApplicationMessageReceivedAsync += handler,
                handler => client.ApplicationMessageReceivedAsync -= handler);

        /// <summary>Observes client connections.</summary>
        /// <returns>An observable sequence of client connection events.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientConnectedEventArgs> Connected() =>
            CreateObservable.FromAsyncEvent<MqttClientConnectedEventArgs>(
                handler => client.ConnectedAsync += handler,
                handler => client.ConnectedAsync -= handler);

        /// <summary>Observes client connections asynchronously.</summary>
        /// <returns>An asynchronous observable sequence of client connection events.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientConnectedEventArgs> ObserveConnected() =>
            CreateObservable.FromAsyncEventSignal<MqttClientConnectedEventArgs>(
                handler => client.ConnectedAsync += handler,
                handler => client.ConnectedAsync -= handler);

        /// <summary>Observes client connection attempts.</summary>
        /// <returns>An observable sequence of client connection attempt events.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientConnectingEventArgs> Connecting() =>
            CreateObservable.FromAsyncEvent<MqttClientConnectingEventArgs>(
                handler => client.ConnectingAsync += handler,
                handler => client.ConnectingAsync -= handler);

        /// <summary>Observes client connection attempts asynchronously.</summary>
        /// <returns>An asynchronous observable sequence of client connection attempt events.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientConnectingEventArgs> ObserveConnecting() =>
            CreateObservable.FromAsyncEventSignal<MqttClientConnectingEventArgs>(
                handler => client.ConnectingAsync += handler,
                handler => client.ConnectingAsync -= handler);

        /// <summary>Observes client disconnections.</summary>
        /// <returns>An observable sequence of client disconnection events.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientDisconnectedEventArgs> Disconnected() =>
            CreateObservable.FromAsyncEvent<MqttClientDisconnectedEventArgs>(
                handler => client.DisconnectedAsync += handler,
                handler => client.DisconnectedAsync -= handler).Synchronize();

        /// <summary>Observes client disconnections asynchronously.</summary>
        /// <returns>An asynchronous observable sequence of client disconnection events.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientDisconnectedEventArgs> ObserveDisconnected() =>
            CreateObservable.FromConcurrentEventSignal<MqttClientDisconnectedEventArgs>(
                handler => client.DisconnectedAsync += handler,
                handler => client.DisconnectedAsync -= handler);

        /// <summary>Observes MQTT packet inspection events.</summary>
        /// <returns>An observable sequence of MQTT packet inspection events.</returns>
        /// <remarks>Subscribe before the client connects, or use <c>WithPacketInspection</c> before
        /// <c>WithClientOptions</c>. The first subscription to a connected client starts with its next connection,
        /// because MQTTnet cannot add packet inspection to an active one.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<InspectMqttPacketEventArgs> InspectPacket() =>
            CreateObservable.FromAsyncEvent<InspectMqttPacketEventArgs>(
                handler => PacketInspection.Attach(client, handler),
                handler => PacketInspection.Detach(client, handler)).Synchronize();

        /// <summary>Observes MQTT packet inspection events asynchronously.</summary>
        /// <returns>An asynchronous observable sequence of MQTT packet inspection events.</returns>
        /// <remarks>Subscribe before the client connects, or use <c>WithPacketInspection</c> before
        /// <c>WithClientOptions</c>. The first subscription to a connected client starts with its next connection,
        /// because MQTTnet cannot add packet inspection to an active one.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<InspectMqttPacketEventArgs> ObserveInspectPacket() =>
            CreateObservable.FromConcurrentEventSignal<InspectMqttPacketEventArgs>(
                handler => PacketInspection.Attach(client, handler),
                handler => PacketInspection.Detach(client, handler));

    }
}
