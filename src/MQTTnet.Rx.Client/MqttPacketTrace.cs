// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Represents one inspected MQTT packet with its decoded content.</summary>
/// <param name="Timestamp">The time at which the packet was decoded.</param>
/// <param name="Direction">The direction in which the packet travelled.</param>
/// <param name="PacketType">The control packet type from the fixed header.</param>
/// <param name="Name">The packet name from the MQTT specification, for example <c>PUBLISH</c>.</param>
/// <param name="PacketIdentifier">The packet identifier, or <see langword="null"/> when the packet has none.</param>
/// <param name="Length">The packet length in bytes, including the fixed header.</param>
/// <param name="Packet">The decoded packet, or <see langword="null"/> when decoding failed.</param>
/// <param name="Raw">The raw packet bytes. They are empty when redaction removed them.</param>
/// <param name="DecodeError">The decoding failure, or <see langword="null"/> when decoding succeeded.</param>
[System.Diagnostics.DebuggerDisplay("MqttPacketTrace: {Direction} {Name}")]
public sealed record MqttPacketTrace(
    DateTimeOffset Timestamp,
    MqttPacketFlowDirection Direction,
    MqttControlPacketType PacketType,
    string Name,
    ushort? PacketIdentifier,
    int Length,
    MqttPacket? Packet,
    ReadOnlyMemory<byte> Raw,
    Exception? DecodeError)
{
    /// <summary>Describes the packet without its user name, password and authentication data.</summary>
    /// <returns>The description.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string Describe() => Describe(false);

    /// <summary>Describes the packet.</summary>
    /// <param name="includeCredentials">Whether to print the user name, password and authentication data.</param>
    /// <returns>The description.</returns>
    public string Describe(bool includeCredentials) =>
        Packet is null
            ? $"{Name}: [Length={Length}] [DecodeError={DecodeError?.Message}]"
            : MqttPacketCredentials.Describe(Packet, includeCredentials);

    /// <summary>Returns the direction and the description without credentials.</summary>
    /// <returns>The display text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override string ToString() => $"{Direction} {Describe()}";
}
