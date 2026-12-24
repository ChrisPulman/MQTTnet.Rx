// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Describes the place of a packet type in an exchange.</summary>
/// <param name="Request">The name of the first packet of the exchange.</param>
/// <param name="IsAnswer">Whether the receiver of the first packet sends this packet.</param>
/// <param name="IsLast">Whether this packet completes the exchange.</param>
internal sealed record ExchangeRole(string Request, bool IsAnswer, bool IsLast)
{
    /// <summary>The first packet of a message.</summary>
    internal const string Publish = "PUBLISH";

    /// <summary>The first packet of a connection.</summary>
    internal const string Connect = "CONNECT";

    /// <summary>Gets the role of a packet type.</summary>
    /// <param name="type">The packet type.</param>
    /// <returns>The role, or null when the packet type is not part of an exchange.</returns>
    internal static ExchangeRole? Find(MqttControlPacketType type) => type switch
    {
        MqttControlPacketType.Publish or MqttControlPacketType.PubRel => new(Publish, false, false),
        MqttControlPacketType.PubAck or MqttControlPacketType.PubComp => new(Publish, true, true),
        MqttControlPacketType.PubRec => new(Publish, true, false),
        MqttControlPacketType.PingReq => new("PINGREQ", false, false),
        MqttControlPacketType.PingResp => new("PINGREQ", true, true),
        _ => FindSessionRole(type),
    };

    /// <summary>Gets the role of a packet type that opens or changes a session.</summary>
    /// <param name="type">The packet type.</param>
    /// <returns>The role, or null when the packet type is not part of an exchange.</returns>
    private static ExchangeRole? FindSessionRole(MqttControlPacketType type) => type switch
    {
        MqttControlPacketType.Connect => new(Connect, false, false),
        MqttControlPacketType.ConnAck => new(Connect, true, true),
        MqttControlPacketType.Subscribe => new("SUBSCRIBE", false, false),
        MqttControlPacketType.SubAck => new("SUBSCRIBE", true, true),
        MqttControlPacketType.Unsubscribe => new("UNSUBSCRIBE", false, false),
        MqttControlPacketType.UnsubAck => new("UNSUBSCRIBE", true, true),
        _ => null,
    };
}
