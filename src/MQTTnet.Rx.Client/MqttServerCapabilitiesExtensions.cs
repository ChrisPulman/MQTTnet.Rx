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
/// MQTTnet does not store the announcement, so subscribe before the client connects. A client that is already connected
/// reports its capabilities after the next connection.
/// </remarks>
public static class MqttServerCapabilitiesExtensions
{
    /// <summary>Provides capabilities for MQTT clients.</summary>
    /// <param name="client">The MQTT client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Observes the broker capabilities of each connection.</summary>
        /// <returns>The capabilities after each successful connection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerCapabilities> ServerCapabilities() =>
            client.Connected().Select(static args => args.ConnectResult.ToServerCapabilities());

        /// <summary>Observes the broker capabilities of each connection asynchronously.</summary>
        /// <returns>The capabilities after each successful connection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerCapabilities> ObserveServerCapabilities() =>
            client.ObserveConnected().Select(static args => args.ConnectResult.ToServerCapabilities());
    }

    /// <summary>Provides capabilities for synchronous MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservable<IMqttClient> clients)
    {
        /// <summary>Observes the broker capabilities of each connection of the most recent client.</summary>
        /// <returns>The capabilities after each successful connection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerCapabilities> ServerCapabilities() =>
            MqttClientSequences.FollowClient(clients, static client => client.ServerCapabilities());
    }

    /// <summary>Provides capabilities for synchronous resilient MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservable<IResilientMqttClient> clients)
    {
        /// <summary>Observes the broker capabilities of each connection of the most recent client.</summary>
        /// <returns>The capabilities after each successful connection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerCapabilities> ServerCapabilities() =>
            MqttClientSequences.FollowClient(clients, static client => client.ServerCapabilities());
    }

    /// <summary>Provides capabilities for asynchronous MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Observes the broker capabilities of each connection of the most recent client.</summary>
        /// <returns>The capabilities after each successful connection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerCapabilities> ServerCapabilities() =>
            clients.ToObservable().ServerCapabilities().ToSignal();
    }

    /// <summary>Provides capabilities for asynchronous resilient MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservableAsync<IResilientMqttClient> clients)
    {
        /// <summary>Observes the broker capabilities of each connection of the most recent client.</summary>
        /// <returns>The capabilities after each successful connection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerCapabilities> ServerCapabilities() =>
            clients.ToObservable().ServerCapabilities().ToSignal();
    }

    /// <summary>Provides capabilities for resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client.</param>
    extension(IResilientMqttClient client)
    {
        /// <summary>Observes the broker capabilities of each connection.</summary>
        /// <returns>The capabilities after each successful connection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerCapabilities> ServerCapabilities() => client.InternalClient.ServerCapabilities();

        /// <summary>Observes the broker capabilities of each connection asynchronously.</summary>
        /// <returns>The capabilities after each successful connection.</returns>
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
