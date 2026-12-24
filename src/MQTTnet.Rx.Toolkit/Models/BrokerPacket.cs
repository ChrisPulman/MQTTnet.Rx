// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Describes one decoded control packet exchanged by the embedded broker.</summary>
/// <param name="Timestamp">The local time when the packet was observed.</param>
/// <param name="Direction">The direction seen from the broker.</param>
/// <param name="ClientId">The identifier of the client at the other end.</param>
/// <param name="Packet">The decoded packet. Observers must not change it.</param>
internal sealed record BrokerPacket(
    DateTimeOffset Timestamp,
    MqttPacketFlowDirection Direction,
    string ClientId,
    MqttPacket Packet)
{
    /// <summary>Gets the protocol version of the connection.</summary>
    public MqttProtocolVersion ProtocolVersion { get; init; } = MqttProtocolVersion.V500;
}
