// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Describes one change of the client connection.</summary>
/// <param name="Timestamp">The local time of the change.</param>
/// <param name="State">The new state.</param>
/// <param name="Reason">The reason code name.</param>
/// <param name="ReasonString">The explanation supplied by the broker, when present.</param>
/// <param name="Attempt">The automatic reconnect attempt, or zero for a connection requested by the user.</param>
internal sealed record ConnectionEvent(
    DateTimeOffset Timestamp,
    ConnectionState State,
    string Reason,
    string? ReasonString,
    int Attempt)
{
    /// <summary>Gets the failure behind the change, when there is one.</summary>
    public Exception? Error { get; init; }

    /// <summary>Gets the time until the next attempt while the state is <see cref="ConnectionState.Reconnecting"/>.</summary>
    public TimeSpan? RetryDelay { get; init; }
}
