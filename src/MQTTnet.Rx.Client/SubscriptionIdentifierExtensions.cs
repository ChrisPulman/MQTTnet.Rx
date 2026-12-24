// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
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

/// <summary>Provides filters for the MQTT 5 subscription identifier of received messages.</summary>
/// <remarks>The identifier shows which subscription a message belongs to when the topic filters overlap.</remarks>
public static class SubscriptionIdentifierExtensions
{
    /// <summary>Provides filters for received messages.</summary>
    /// <param name="messages">The received messages.</param>
    extension(IObservable<MqttApplicationMessageReceivedEventArgs> messages)
    {
        /// <summary>Keeps the messages of one subscription.</summary>
        /// <param name="subscriptionIdentifier">The identifier that was sent with the subscription.</param>
        /// <returns>The messages that carry the identifier.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessageReceivedEventArgs> WhereSubscriptionIdentifier(uint subscriptionIdentifier) =>
            messages.Where(message => HasSubscriptionIdentifier(message, subscriptionIdentifier));
    }

    /// <summary>Provides filters for asynchronously received messages.</summary>
    /// <param name="messages">The received messages.</param>
    extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> messages)
    {
        /// <summary>Keeps the messages of one subscription.</summary>
        /// <param name="subscriptionIdentifier">The identifier that was sent with the subscription.</param>
        /// <returns>The messages that carry the identifier.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereSubscriptionIdentifier(uint subscriptionIdentifier) =>
            messages.Where(message => HasSubscriptionIdentifier(message, subscriptionIdentifier));
    }

    /// <summary>Determines whether a message carries an identifier.</summary>
    /// <param name="message">The received message.</param>
    /// <param name="subscriptionIdentifier">The identifier.</param>
    /// <returns><see langword="true"/> when the message carries the identifier.</returns>
    private static bool HasSubscriptionIdentifier(MqttApplicationMessageReceivedEventArgs message, uint subscriptionIdentifier) =>
        message.ApplicationMessage.SubscriptionIdentifiers is { } identifiers && identifiers.Contains(subscriptionIdentifier);
}
