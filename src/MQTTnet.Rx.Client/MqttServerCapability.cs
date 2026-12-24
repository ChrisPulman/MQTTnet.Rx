// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Names the broker capabilities that limit messages and subscriptions.</summary>
public enum MqttServerCapability
{
    /// <summary>The highest quality of service of published messages.</summary>
    MaximumQoS = 0,

    /// <summary>The support of retained messages.</summary>
    Retain = 1,

    /// <summary>The number of topic aliases that the broker accepts.</summary>
    TopicAlias = 2,

    /// <summary>The largest packet that the broker accepts.</summary>
    MaximumPacketSize = 3,

    /// <summary>The support of topic filters with wildcards.</summary>
    WildcardSubscription = 4,

    /// <summary>The support of shared subscriptions.</summary>
    SharedSubscription = 5,

    /// <summary>The support of subscription identifiers.</summary>
    SubscriptionIdentifier = 6,
}
