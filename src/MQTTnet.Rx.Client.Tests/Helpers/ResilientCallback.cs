// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Selects a callback of the resilient client.</summary>
public enum ResilientCallback
{
    /// <summary>The client connected.</summary>
    Connected = 0,

    /// <summary>The connection was lost.</summary>
    Disconnected = 1,

    /// <summary>A connection attempt failed.</summary>
    ConnectingFailed = 2,

    /// <summary>The connection state changed.</summary>
    ConnectionStateChanged = 3,

    /// <summary>The broker answered a subscription request.</summary>
    SubscriptionsChanged = 4,

    /// <summary>A subscription request failed.</summary>
    SynchronizingSubscriptionsFailed = 5,

    /// <summary>A message arrived.</summary>
    ApplicationMessageReceived = 6,

    /// <summary>A message is about to be published.</summary>
    InterceptingPublishMessage = 7,

    /// <summary>A message was published.</summary>
    ApplicationMessageProcessed = 8,

    /// <summary>A message was dropped.</summary>
    ApplicationMessageSkipped = 9,

    /// <summary>The number of queued messages changed.</summary>
    PendingCountChanged = 10,

    /// <summary>The reconnect policy decides about another attempt.</summary>
    ShouldRetryConnect = 11,

    /// <summary>The application decides about another publication.</summary>
    ShouldRetryPublish = 12,

    /// <summary>The application decides about a server redirect.</summary>
    ServerRedirect = 13,

    /// <summary>The underlying client is about to connect.</summary>
    Connecting = 14,

    /// <summary>The underlying client is about to send a PUBLISH packet.</summary>
    InspectPublish = 15,

    /// <summary>The underlying client is about to send a SUBSCRIBE packet.</summary>
    InspectSubscribe = 16,
}
