// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Shortens the session calls that most tests make with default options.</summary>
internal static class ToolkitSessionExtensions
{
    /// <summary>Extends a session.</summary>
    /// <param name="session">The session.</param>
    extension(IToolkitSession session)
    {
        /// <summary>Starts the embedded broker on the loopback addresses.</summary>
        /// <param name="port">The TCP port.</param>
        /// <param name="cancellationToken">Cancels the start.</param>
        /// <returns>The asynchronous start.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Task StartEmbeddedServerAsync(int port, CancellationToken cancellationToken) =>
            session.StartEmbeddedServerAsync(new(port, BrokerBindScope.Loopback, null), cancellationToken);

        /// <summary>Connects without automatic reconnects.</summary>
        /// <param name="options">The client options.</param>
        /// <param name="cancellationToken">Cancels the attempt.</param>
        /// <returns>The asynchronous attempt.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Task ConnectAsync(MqttClientOptions options, CancellationToken cancellationToken) =>
            session.ConnectAsync(new(options, null), cancellationToken);

        /// <summary>Subscribes with the options of an editor.</summary>
        /// <param name="subscription">The editor.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The listed subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Task<SubscriptionEntry> SubscribeAsync(SubscriptionViewModel subscription, CancellationToken cancellationToken) =>
            session.SubscribeAsync(subscription.ToRequest(), cancellationToken);

        /// <summary>Subscribes to a topic filter with default options.</summary>
        /// <param name="topicFilter">The topic filter.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The listed subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Task<SubscriptionEntry> SubscribeAsync(string topicFilter, CancellationToken cancellationToken) =>
            session.SubscribeAsync(new SubscriptionViewModel { TopicFilter = topicFilter }, cancellationToken);

        /// <summary>Observes the received messages without their origin.</summary>
        /// <param name="onMessage">Receives each message.</param>
        /// <returns>The subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IDisposable ObserveMessages(Action<ReceivedMqttMessage> onMessage) =>
            session.Messages.SubscribePrimitives(message => onMessage(message.Message));

        /// <summary>Observes when the client connects and disconnects.</summary>
        /// <param name="onChange">Receives whether the client is connected. Planned attempts are omitted.</param>
        /// <returns>The subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IDisposable ObserveConnected(Action<bool> onChange) => session.Connection.SubscribePrimitives(change =>
        {
            if (change.State is ConnectionState.Connected or ConnectionState.Disconnected)
            {
                onChange(change.State == ConnectionState.Connected);
            }
        });
    }
}
