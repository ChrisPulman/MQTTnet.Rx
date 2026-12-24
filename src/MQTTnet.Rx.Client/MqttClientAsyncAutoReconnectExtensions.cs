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

/// <summary>Provides automatic reconnection for asynchronous MQTT client sequences.</summary>
public static class MqttClientAsyncAutoReconnectExtensions
{
    /// <summary>The default delay before reconnecting.</summary>
    private static readonly TimeSpan DefaultReconnectDelay = TimeSpan.FromSeconds(5);

    /// <summary>Provides connection recovery for asynchronous MQTT client sequences.</summary>
    /// <param name="clients">The asynchronous MQTT client sequence.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Monitors disconnections and reconnects without an attempt limit.</summary>
        /// <returns>The auto-reconnecting client sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IMqttClient> WithAutoReconnect() => clients.WithAutoReconnect(null, 0);

        /// <summary>Monitors disconnections and reconnects without an attempt limit.</summary>
        /// <param name="reconnectDelay">The delay before each reconnect attempt.</param>
        /// <returns>The auto-reconnecting client sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IMqttClient> WithAutoReconnect(TimeSpan? reconnectDelay) =>
            clients.WithAutoReconnect(reconnectDelay, 0);

        /// <summary>Monitors disconnections and reconnects at a fixed interval.</summary>
        /// <param name="reconnectDelay">The delay before each reconnect attempt.</param>
        /// <param name="maxReconnectAttempts">The maximum attempts; zero means unlimited.</param>
        /// <returns>The auto-reconnecting client sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IMqttClient> WithAutoReconnect(
            TimeSpan? reconnectDelay,
            int maxReconnectAttempts) =>
            clients.WithAutoReconnect(
                MqttReconnectPolicy.Fixed(reconnectDelay ?? DefaultReconnectDelay, maxReconnectAttempts),
                TimeProvider.System);

        /// <summary>Monitors disconnections and reconnects as a policy allows.</summary>
        /// <param name="policy">Controls the delays and the number of attempts.</param>
        /// <returns>A sequence that emits each client after every successful connection.</returns>
        /// <remarks>A refused connection counts as a failed attempt. When the policy ends the attempts, the sequence
        /// reports the last failure and keeps monitoring for later disconnections. It does not complete once it has
        /// emitted a client.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [OverloadResolutionPriority(-1)]
        public IObservableAsync<IMqttClient> WithAutoReconnect(MqttReconnectPolicy policy) =>
            clients.WithAutoReconnect(policy, TimeProvider.System);

        /// <summary>Monitors disconnections and reconnects as a policy allows, using a time source.</summary>
        /// <param name="policy">Controls the delays and the number of attempts.</param>
        /// <param name="timeProvider">The time source for the delays and the connection timeout.</param>
        /// <returns>A sequence that emits each client after every successful connection.</returns>
        /// <remarks>A refused connection counts as a failed attempt. When the policy ends the attempts, the sequence
        /// reports the last failure and keeps monitoring for later disconnections. It does not complete once it has
        /// emitted a client.</remarks>
        public IObservableAsync<IMqttClient> WithAutoReconnect(MqttReconnectPolicy policy, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(policy);
            ArgumentNullException.ThrowIfNull(timeProvider);

            return SignalAsync.Create<IMqttClient>((observer, cancellationToken) =>
                new AsyncAutoReconnectSubscription(observer, policy, timeProvider, cancellationToken).StartAsync(clients));
        }
    }
}
