// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Describes a problem of the embedded broker and how often it occurred.</summary>
/// <param name="Kind">The kind of the problem.</param>
/// <param name="ClientId">The affected client.</param>
/// <param name="Detail">The topic or the reason.</param>
/// <param name="Count">The number of occurrences.</param>
/// <param name="LastSeen">The local time of the latest occurrence.</param>
internal sealed record BrokerIncident(BrokerIncidentKind Kind, string ClientId, string Detail, long Count, DateTimeOffset LastSeen)
{
    /// <summary>Gets the kind in the words of the user.</summary>
    public string Problem => Kind switch
    {
        BrokerIncidentKind.ConnectionDenied => "Connection denied",
        BrokerIncidentKind.ClientReplaced => "Client ID used twice",
        BrokerIncidentKind.MessageDropped => "Dropped, queue full",
        _ => "No subscriber",
    };
}
