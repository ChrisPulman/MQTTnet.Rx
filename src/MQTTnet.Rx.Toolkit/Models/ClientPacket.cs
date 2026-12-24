// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Describes one raw control packet sent or received by the Toolkit client.</summary>
/// <param name="Timestamp">The local time when the packet was observed.</param>
/// <param name="Direction">The direction seen from the client.</param>
/// <param name="ProtocolVersion">The protocol version needed to decode the packet.</param>
/// <param name="Data">The complete packet, including the fixed header. Observers must not change it.</param>
internal sealed record ClientPacket(
    DateTimeOffset Timestamp,
    MqttPacketFlowDirection Direction,
    MqttProtocolVersion ProtocolVersion,
    byte[] Data);
