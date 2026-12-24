// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Describes a session of the embedded broker.</summary>
/// <param name="ClientId">The client identifier.</param>
/// <param name="State">Whether the client is connected, or since when it is offline.</param>
/// <param name="CreatedAt">The local time when the session was created.</param>
/// <param name="Expiry">How long the session stays after the client disconnects.</param>
/// <param name="PendingMessages">The messages that wait for the client.</param>
/// <param name="Subscriptions">The number of subscriptions.</param>
internal sealed record BrokerSessionInfo(
    string ClientId,
    string State,
    DateTimeOffset CreatedAt,
    string Expiry,
    long PendingMessages,
    int Subscriptions);
