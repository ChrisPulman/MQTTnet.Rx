// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Describes one observed control packet. It holds no credentials and at most <see cref="MaximumBytes"/> bytes of its content.</summary>
internal sealed class PacketEntry
{
    /// <summary>The number of bytes kept per packet, so that large messages do not fill the memory.</summary>
    internal const int MaximumBytes = 8 * 1024;

    /// <summary>The text of a flag that is set.</summary>
    private const string SetText = "yes";

    /// <summary>The text of a flag that is not set.</summary>
    private const string UnsetText = "no";

    /// <summary>Gets the position of the packet in the order of observation.</summary>
    public required long Sequence { get; init; }

    /// <summary>Gets the local time when the packet was observed.</summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>Gets the connection end that observed the packet.</summary>
    public required MessageOrigin Origin { get; init; }

    /// <summary>Gets the direction seen from <see cref="Origin"/>.</summary>
    public required MqttPacketFlowDirection Direction { get; init; }

    /// <summary>Gets the client identifier of the connection.</summary>
    public required string ClientId { get; init; }

    /// <summary>Gets the packet type.</summary>
    public required MqttControlPacketType PacketType { get; init; }

    /// <summary>Gets the packet name from the MQTT specification.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the packet identifier, or null when the packet has none.</summary>
    public ushort? PacketIdentifier { get; init; }

    /// <summary>Gets the packet size in bytes with the fixed header, or null when the packet cannot be measured.</summary>
    public int? Length { get; init; }

    /// <summary>Gets the topic of a message, or the topic filters of a subscription.</summary>
    public string Topic { get; init; } = string.Empty;

    /// <summary>Gets the quality of service of a message, or the requested levels of a subscription.</summary>
    public string QualityOfService { get; init; } = string.Empty;

    /// <summary>Gets the outcome reported by the packet, or null when its type has none.</summary>
    public PacketReason? Reason { get; init; }

    /// <summary>Gets the size of the message payload in bytes.</summary>
    public long PayloadLength { get; init; }

    /// <summary>Gets the decoded packet without credentials, or null when it could not be decoded or is too large. Its payload can be shortened.</summary>
    public MqttPacket? Packet { get; init; }

    /// <summary>Gets the first bytes of the packet. They are empty for packets of the embedded broker and for packets with credentials.</summary>
    public ReadOnlyMemory<byte> Raw { get; init; }

    /// <summary>Gets the reason why the packet could not be decoded, or null.</summary>
    public string? DecodeError { get; init; }

    /// <summary>Gets the text for <see cref="Origin"/>.</summary>
    public string Source => Origin == MessageOrigin.Client ? "Client" : "Broker";

    /// <summary>Gets the text for <see cref="Direction"/>.</summary>
    public string DirectionText => Direction == MqttPacketFlowDirection.Outbound ? "Sent" : "Received";

    /// <summary>Gets the text for the flag of a repeated message, which is empty when the flag is not set.</summary>
    public string DuplicateText => Packet is MqttPublishPacket { Dup: true } ? SetText : string.Empty;

    /// <summary>Gets the text for the retain flag of a message, which is empty when the flag is not set.</summary>
    public string RetainText => Packet is MqttPublishPacket { Retain: true } ? SetText : string.Empty;

    /// <summary>Gets the reason code names, or the note that the packet could not be decoded.</summary>
    public string ReasonText => DecodeError is null ? Reason?.Name ?? string.Empty : "Cannot be decoded";

    /// <summary>Gets a value indicating whether the packet reports a failure or could not be decoded.</summary>
    public bool IsFailure => DecodeError is not null || Reason is { IsFailure: true };

    /// <summary>Formats a flag.</summary>
    /// <param name="value">The flag.</param>
    /// <returns>The text.</returns>
    internal static string FormatFlag(bool value) => value ? SetText : UnsetText;
}
