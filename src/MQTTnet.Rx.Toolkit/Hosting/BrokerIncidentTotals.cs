// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Counts every problem since the broker started, including the ones that are not listed.</summary>
/// <param name="ConnectionsDenied">The refused connections.</param>
/// <param name="ClientsReplaced">The clients that lost their connection to another client with the same identifier.</param>
/// <param name="MessagesDropped">The messages discarded because of a full queue.</param>
/// <param name="MessagesWithoutSubscriber">The messages that no client received.</param>
internal readonly record struct BrokerIncidentTotals(
    long ConnectionsDenied,
    long ClientsReplaced,
    long MessagesDropped,
    long MessagesWithoutSubscriber);
