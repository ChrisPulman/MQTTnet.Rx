// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Selects the packets shown by the packet monitor.</summary>
/// <param name="Text">The text to find in the topic, the client identifier, the packet name, the packet identifier or the reason.</param>
/// <param name="Group">The packet types to show.</param>
/// <param name="Origin">The observer to show, or null for both.</param>
/// <param name="IsFailureRequired">Whether only packets that report a failure are shown.</param>
internal sealed record PacketFilter(string Text, PacketGroup Group, MessageOrigin? Origin, bool IsFailureRequired)
{
    /// <summary>Gets the filter that shows every packet.</summary>
    internal static PacketFilter All { get; } = new(string.Empty, PacketGroup.All, null, false);

    /// <summary>Determines whether a packet is shown.</summary>
    /// <param name="entry">The packet.</param>
    /// <returns><see langword="true"/> when the packet matches every condition.</returns>
    internal bool Matches(PacketEntry entry) =>
        (Group == PacketGroup.All || Group == GetGroup(entry.PacketType))
        && (Origin is null || Origin == entry.Origin)
        && (!IsFailureRequired || entry.IsFailure)
        && (string.IsNullOrWhiteSpace(Text) || ContainsText(entry, Text.Trim()));

    /// <summary>Determines whether one of the searched values contains a text.</summary>
    /// <param name="entry">The packet.</param>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when a value contains the text.</returns>
    private static bool ContainsText(PacketEntry entry, string text) =>
        entry.Topic.Contains(text, StringComparison.OrdinalIgnoreCase)
        || entry.ClientId.Contains(text, StringComparison.OrdinalIgnoreCase)
        || entry.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
        || entry.ReasonText.Contains(text, StringComparison.OrdinalIgnoreCase)
        || (ushort.TryParse(text, out var identifier) && entry.PacketIdentifier == identifier);

    /// <summary>Gets the group of a packet type.</summary>
    /// <param name="type">The packet type.</param>
    /// <returns>The group.</returns>
    private static PacketGroup GetGroup(MqttControlPacketType type) => type switch
    {
        MqttControlPacketType.Publish => PacketGroup.Messages,
        >= MqttControlPacketType.PubAck and <= MqttControlPacketType.PubComp => PacketGroup.Acknowledgements,
        >= MqttControlPacketType.Subscribe and <= MqttControlPacketType.UnsubAck => PacketGroup.Subscriptions,
        MqttControlPacketType.PingReq or MqttControlPacketType.PingResp => PacketGroup.KeepAlive,
        _ => PacketGroup.Connection,
    };
}
