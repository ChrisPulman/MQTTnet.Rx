// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Describes where and when a packet was observed.</summary>
/// <param name="Timestamp">The local time.</param>
/// <param name="Origin">The connection end that observed the packet.</param>
/// <param name="Direction">The direction seen from that end.</param>
/// <param name="ClientId">The client identifier of the connection.</param>
internal sealed record PacketSource(DateTimeOffset Timestamp, MessageOrigin Origin, MqttPacketFlowDirection Direction, string ClientId)
{
    /// <summary>Gets a value indicating whether other observers use the same packet.</summary>
    public bool IsShared { get; init; }

    /// <summary>Gets the topic when it differs from the topic in the packet, or null.</summary>
    public string? Topic { get; init; }

    /// <summary>Gets the kept packet bytes.</summary>
    public ReadOnlyMemory<byte> Raw { get; init; }

    /// <summary>Gets the reason why the packet could not be decoded, or null.</summary>
    public string? DecodeError { get; init; }
}
