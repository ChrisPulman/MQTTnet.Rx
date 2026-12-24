// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.SystemTopics;

/// <summary>Defines the groups of broker metrics in the order of their display.</summary>
internal enum SystemMetricGroup
{
    /// <summary>The software and its resources.</summary>
    Broker = 0,

    /// <summary>The clients and sessions.</summary>
    Clients = 1,

    /// <summary>The subscriptions.</summary>
    Subscriptions = 2,

    /// <summary>The published, stored and retained messages.</summary>
    Messages = 3,

    /// <summary>The bytes and control packets.</summary>
    Traffic = 4,

    /// <summary>The averages of the last minutes.</summary>
    Load = 5,

    /// <summary>The connections to other brokers.</summary>
    Bridges = 6,

    /// <summary>Everything else.</summary>
    Other = 7,
}
