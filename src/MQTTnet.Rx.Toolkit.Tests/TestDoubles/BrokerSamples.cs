// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.SystemTopics;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Creates a broker state with two entries in every table. The entries are in descending order in every column.</summary>
internal static class BrokerSamples
{
    /// <summary>The first text in alphabetical order.</summary>
    internal const string Low = "a";

    /// <summary>The last text in alphabetical order.</summary>
    internal const string High = "b";

    /// <summary>The later time.</summary>
    private static readonly DateTimeOffset Later = DateTimeOffset.UnixEpoch.AddDays(1);

    /// <summary>Creates a broker state.</summary>
    /// <returns>The state.</returns>
    internal static BrokerSnapshot CreateSnapshot() => BrokerSnapshot.Empty with
    {
        Clients = CreatePage<BrokerClientInfo>(
            new(High, High, High, High, Later, Later, 1, 1, 1, 1),
            new(Low, Low, Low, Low, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, 0, 0, 0, 0)),
        Sessions = CreatePage<BrokerSessionInfo>(new(High, High, Later, High, 1, 1), new(Low, Low, DateTimeOffset.UnixEpoch, Low, 0, 0)),
        Subscriptions = CreatePage<BrokerSubscriptionInfo>(new(High, High, 1, High), new(Low, Low, 0, Low)),
        RetainedMessages = CreatePage<BrokerRetainedMessageInfo>(new(High, High, 1, 1), new(Low, Low, 0, 0)),
        Incidents = CreatePage<BrokerIncident>(
            new(BrokerIncidentKind.NoSubscriber, High, High, 1, Later),
            new(BrokerIncidentKind.ConnectionDenied, Low, Low, 0, DateTimeOffset.UnixEpoch)),
    };

    /// <summary>Creates two broker metrics.</summary>
    /// <returns>The metrics.</returns>
    internal static IReadOnlyList<SystemMetric> CreateMetrics() =>
    [
        new(High, SystemMetricGroup.Clients, High, High, High, Later),
        new(Low, SystemMetricGroup.Broker, Low, Low, Low, DateTimeOffset.UnixEpoch),
    ];

    /// <summary>Creates a complete page.</summary>
    /// <typeparam name="T">The entry type.</typeparam>
    /// <param name="first">The first entry.</param>
    /// <param name="second">The second entry.</param>
    /// <returns>The page.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static BrokerPage<T> CreatePage<T>(T first, T second) => new([first, second], 1 + 1, 1 + 1);
}
