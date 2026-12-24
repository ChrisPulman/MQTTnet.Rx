// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Reads the packets of the embedded broker, which supplies them already decoded. Callers must not read packets concurrently.</summary>
/// <param name="factory">Creates the entries.</param>
internal sealed class BrokerPacketReader(PacketEntryFactory factory)
{
    /// <summary>The initial and the largest kept size of the buffers that encode packets.</summary>
    private const int BufferSize = 4 * 1024;

    /// <summary>Encodes the packets of each protocol version.</summary>
    private readonly Dictionary<MqttProtocolVersion, MqttPacketFormatterAdapter> _formatters = [];

    /// <summary>Reads a packet.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The entry.</returns>
    internal PacketEntry Read(BrokerPacket packet)
    {
        var (type, name) = Identify(packet.Packet);
        var kept = (MqttPacket?)packet.Packet;
        var length = Encode(packet, out var encoded);
        if (type is MqttControlPacketType.Connect or MqttControlPacketType.ConnAck or MqttControlPacketType.Auth)
        {
            // Other observers use the original, so the credentials are removed from a copy.
            var decoder = new MqttPacketDecoder(new() { ProtocolVersion = packet.ProtocolVersion, RedactCredentials = true });
            kept = length is null ? null : decoder.Decode(new(packet.Direction, encoded.ToArray())).Packet;
        }

        return factory.Create(
            new(packet.Timestamp, MessageOrigin.Broker, packet.Direction, packet.ClientId) { IsShared = true },
            type,
            name,
            kept,
            length);
    }

    /// <summary>Gets the type and the name of a packet.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The type and the name from the MQTT specification.</returns>
    private static (MqttControlPacketType Type, string Name) Identify(MqttPacket packet) => packet switch
    {
        MqttPublishPacket => (MqttControlPacketType.Publish, "PUBLISH"),
        MqttPubAckPacket => (MqttControlPacketType.PubAck, "PUBACK"),
        MqttPubRecPacket => (MqttControlPacketType.PubRec, "PUBREC"),
        MqttPubRelPacket => (MqttControlPacketType.PubRel, "PUBREL"),
        MqttPubCompPacket => (MqttControlPacketType.PubComp, "PUBCOMP"),
        MqttPingReqPacket => (MqttControlPacketType.PingReq, "PINGREQ"),
        MqttPingRespPacket => (MqttControlPacketType.PingResp, "PINGRESP"),
        _ => IdentifySessionPacket(packet),
    };

    /// <summary>Gets the type and the name of a packet that opens, changes or ends a session.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The type and the name from the MQTT specification.</returns>
    private static (MqttControlPacketType Type, string Name) IdentifySessionPacket(MqttPacket packet) => packet switch
    {
        MqttConnectPacket => (MqttControlPacketType.Connect, "CONNECT"),
        MqttConnAckPacket => (MqttControlPacketType.ConnAck, "CONNACK"),
        MqttSubscribePacket => (MqttControlPacketType.Subscribe, "SUBSCRIBE"),
        MqttSubAckPacket => (MqttControlPacketType.SubAck, "SUBACK"),
        MqttUnsubscribePacket => (MqttControlPacketType.Unsubscribe, "UNSUBSCRIBE"),
        MqttUnsubAckPacket => (MqttControlPacketType.UnsubAck, "UNSUBACK"),
        MqttDisconnectPacket => (MqttControlPacketType.Disconnect, "DISCONNECT"),
        _ => (MqttControlPacketType.Auth, "AUTH"),
    };

    /// <summary>Encodes a packet, because the broker does not supply its bytes.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="encoded">The encoded packet, which is valid until the next call.</param>
    /// <returns>The size in bytes, or null when the packet cannot be encoded.</returns>
    private int? Encode(BrokerPacket packet, out MqttPacketBuffer encoded)
    {
        ref var formatter = ref CollectionsMarshal.GetValueRefOrAddDefault(_formatters, packet.ProtocolVersion, out _);
        formatter ??= new(packet.ProtocolVersion, new(BufferSize, BufferSize));

        try
        {
            formatter.Cleanup();
            encoded = formatter.Encode(packet.Packet);
            return encoded.Length;
        }
        catch (Exception)
        {
            encoded = default;
            return null;
        }
    }
}
