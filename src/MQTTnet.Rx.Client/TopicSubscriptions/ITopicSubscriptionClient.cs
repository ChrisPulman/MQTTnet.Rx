// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Defines the client operations that a topic hub needs.</summary>
internal interface ITopicSubscriptionClient
{
    /// <summary>Attaches a hub to the received messages and to new connections.</summary>
    /// <param name="onMessage">Receives every message of the client.</param>
    /// <param name="onConnected">Receives each new connection, and whether the broker kept the session, when the hub must restore its subscription.</param>
    /// <returns>The attachment.</returns>
    IDisposable Attach(Action<MqttApplicationMessageReceivedEventArgs> onMessage, Action<bool> onConnected);

    /// <summary>Requests a subscription.</summary>
    /// <param name="request">The requested topic filter.</param>
    /// <param name="timeProvider">The clock that measures the time limit of the request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes when the client accepted the request.</returns>
    Task SubscribeAsync(TopicSubscriptionRequest request, TimeProvider timeProvider, CancellationToken cancellationToken);

    /// <summary>Removes a subscription.</summary>
    /// <param name="topic">The topic filter.</param>
    /// <returns>A task that completes when the client accepted the request.</returns>
    Task UnsubscribeAsync(string topic);
}
