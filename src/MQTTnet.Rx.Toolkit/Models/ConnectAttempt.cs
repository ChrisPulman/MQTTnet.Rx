// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Stores what the client requested and what the broker answered, for accepted and refused connections.</summary>
/// <param name="Timestamp">The local time of the answer.</param>
/// <param name="Options">The requested options.</param>
/// <param name="Result">The broker's CONNACK values.</param>
internal sealed record ConnectAttempt(
    DateTimeOffset Timestamp,
    MqttClientOptions Options,
    MqttClientConnectResult Result)
{
    /// <summary>Gets the requested keep alive. The options hold the value of the broker while the client is connected.</summary>
    public TimeSpan RequestedKeepAlive { get; init; } = Options.KeepAlivePeriod;
}
