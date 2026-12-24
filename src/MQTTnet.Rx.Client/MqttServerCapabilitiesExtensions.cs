// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Observes what brokers announce when they accept a connection.</summary>
/// <remarks>
/// A client that is connected already reports its capabilities at once when this library connected it, for example with
/// <c>WithClientOptions</c>. MQTTnet does not store the announcement, so any other client reports them after its next
/// connection. Subscribe before such a client connects.
/// </remarks>
public static class MqttServerCapabilitiesExtensions
{
    /// <summary>Provides capabilities for MQTT clients.</summary>
    /// <param name="client">The MQTT client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Observes the broker capabilities of each connection.</summary>
        /// <returns>The capabilities of the current connection, when they are known, and of each later one.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerCapabilities> ServerCapabilities() =>
            ConnectResultSubscription.Observe(client).Select(static result => result.ToServerCapabilities());

        /// <summary>Observes the broker capabilities of each connection asynchronously.</summary>
        /// <returns>The capabilities of the current connection, when they are known, and of each later one.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerCapabilities> ObserveServerCapabilities() =>
            client.ServerCapabilities().ToSignal();

        /// <summary>Makes the client use the keep alive that a broker demands, which MQTTnet does not do.</summary>
        /// <returns>The same client.</returns>
        /// <remarks>
        /// Clients of this library do this already. Call it for a client that you created with MQTTnet and connect
        /// yourself, before it connects. <see cref="MqttClientOptions.KeepAlivePeriod"/> then holds the demanded value
        /// while the connection lasts.
        /// </remarks>
        public IMqttClient UseServerKeepAlive()
        {
            ArgumentNullException.ThrowIfNull(client);
            ServerKeepAlive.Follow(client);
            return client;
        }
    }

    /// <summary>Provides capabilities for synchronous MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservable<IMqttClient> clients)
    {
        /// <summary>Observes the broker capabilities of each connection of the most recent client.</summary>
        /// <returns>The capabilities of the current connection, when they are known, and of each later one.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerCapabilities> ServerCapabilities() =>
            MqttClientSequences.FollowClient(clients, static client => client.ServerCapabilities());
    }

    /// <summary>Provides capabilities for synchronous resilient MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservable<IResilientMqttClient> clients)
    {
        /// <summary>Observes the broker capabilities of each connection of the most recent client.</summary>
        /// <returns>The capabilities of the current connection, when they are known, and of each later one.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerCapabilities> ServerCapabilities() =>
            MqttClientSequences.FollowClient(clients, static client => client.ServerCapabilities());
    }

    /// <summary>Provides capabilities for asynchronous MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Observes the broker capabilities of each connection of the most recent client.</summary>
        /// <returns>The capabilities of the current connection, when they are known, and of each later one.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerCapabilities> ServerCapabilities() =>
            clients.ToObservable().ServerCapabilities().ToSignal();
    }

    /// <summary>Provides capabilities for asynchronous resilient MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservableAsync<IResilientMqttClient> clients)
    {
        /// <summary>Observes the broker capabilities of each connection of the most recent client.</summary>
        /// <returns>The capabilities of the current connection, when they are known, and of each later one.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerCapabilities> ServerCapabilities() =>
            clients.ToObservable().ServerCapabilities().ToSignal();
    }

    /// <summary>Provides capabilities for resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client.</param>
    extension(IResilientMqttClient client)
    {
        /// <summary>Observes the broker capabilities of each connection.</summary>
        /// <returns>The capabilities of the current connection, when they are known, and of each later one.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerCapabilities> ServerCapabilities() => client.InternalClient.ServerCapabilities();

        /// <summary>Observes the broker capabilities of each connection asynchronously.</summary>
        /// <returns>The capabilities of the current connection, when they are known, and of each later one.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerCapabilities> ObserveServerCapabilities() =>
            client.InternalClient.ObserveServerCapabilities();
    }

    /// <summary>Provides capabilities for connection results.</summary>
    /// <param name="result">The connection result.</param>
    extension(MqttClientConnectResult result)
    {
        /// <summary>Reads the broker capabilities.</summary>
        /// <returns>The capabilities, with the defaults of the MQTT specification for values that are not announced.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttServerCapabilities ToServerCapabilities() => MqttServerCapabilities.From(result);
    }
}
