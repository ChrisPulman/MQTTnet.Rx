// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Describes the load of the embedded broker at one point in time.</summary>
/// <param name="CapturedAt">The local time of the values.</param>
/// <param name="ConnectedClients">The number of connected clients.</param>
/// <param name="Sessions">The number of sessions, including the ones without a connected client.</param>
/// <param name="MaximumClients">The greatest number of clients that were connected at the same time.</param>
/// <param name="Subscriptions">The number of subscriptions.</param>
/// <param name="RetainedMessages">The number of retained messages.</param>
/// <param name="Traffic">The traffic since the start.</param>
/// <param name="Incidents">The problems since the start.</param>
internal sealed record BrokerStatistics(
    DateTimeOffset CapturedAt,
    int ConnectedClients,
    int Sessions,
    int MaximumClients,
    int Subscriptions,
    int RetainedMessages,
    BrokerTraffic Traffic,
    BrokerIncidentTotals Incidents);
