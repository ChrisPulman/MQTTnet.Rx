// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Holds everything the broker monitor shows.</summary>
/// <param name="Statistics">The load.</param>
/// <param name="Clients">The connected clients.</param>
/// <param name="Sessions">The sessions.</param>
/// <param name="Subscriptions">The subscriptions.</param>
/// <param name="RetainedMessages">The retained messages.</param>
/// <param name="Incidents">The problems, starting with the newest.</param>
/// <param name="UnlistedIncidents">The number of problems that are counted but not listed.</param>
internal sealed record BrokerSnapshot(
    BrokerStatistics Statistics,
    BrokerPage<BrokerClientInfo> Clients,
    BrokerPage<BrokerSessionInfo> Sessions,
    BrokerPage<BrokerSubscriptionInfo> Subscriptions,
    BrokerPage<BrokerRetainedMessageInfo> RetainedMessages,
    BrokerPage<BrokerIncident> Incidents,
    long UnlistedIncidents)
{
    /// <summary>Gets the state of a broker that is not running.</summary>
    internal static BrokerSnapshot Empty { get; } = new(
        new(default, 0, 0, 0, 0, 0, default, default),
        BrokerPage<BrokerClientInfo>.Empty,
        BrokerPage<BrokerSessionInfo>.Empty,
        BrokerPage<BrokerSubscriptionInfo>.Empty,
        BrokerPage<BrokerRetainedMessageInfo>.Empty,
        BrokerPage<BrokerIncident>.Empty,
        0);
}
