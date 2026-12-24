// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Decodes the packets of the Toolkit client. Callers must not read packets concurrently.</summary>
/// <param name="factory">Creates the entries.</param>
internal sealed class ClientPacketReader(PacketEntryFactory factory)
{
    /// <summary>Decodes the packet bytes and removes credentials.</summary>
    private readonly MqttPacketDecoder _decoder = new(new() { RedactCredentials = true });

    /// <summary>Resolves the topic aliases defined by the broker.</summary>
    private readonly InboundTopicAliasMap _receivedAliases = new();

    /// <summary>Resolves the topic aliases defined by the client.</summary>
    private readonly InboundTopicAliasMap _sentAliases = new();

    /// <summary>Stores the client identifier, which the broker can assign.</summary>
    private string _clientId = string.Empty;

    /// <summary>Decodes a packet.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The entry. A decoding failure is part of the entry.</returns>
    internal PacketEntry Read(ClientPacket packet)
    {
        var trace = _decoder.Decode(new(packet.Direction, packet.Data));
        var topic = Follow(trace.Packet, packet.Direction);
        var raw = trace.Raw.Length > PacketEntry.MaximumBytes ? trace.Raw[..PacketEntry.MaximumBytes].ToArray() : trace.Raw;
        return factory.Create(
            new(packet.Timestamp, MessageOrigin.Client, packet.Direction, _clientId) { Topic = topic, Raw = raw, DecodeError = trace.DecodeError?.Message },
            trace.PacketType,
            trace.Name,
            trace.Packet,
            trace.Length);
    }

    /// <summary>Remembers the state of the connection that later packets depend on.</summary>
    /// <param name="packet">The decoded packet.</param>
    /// <param name="direction">The direction seen from the client.</param>
    /// <returns>The complete topic of a message, or null when the packet itself has the best description.</returns>
    private string? Follow(MqttPacket? packet, MqttPacketFlowDirection direction)
    {
        switch (packet)
        {
            case MqttConnectPacket connect:
                {
                    _clientId = connect.ClientId ?? string.Empty;
                    _receivedAliases.Reset();
                    _sentAliases.Reset();
                    return null;
                }

            case MqttConnAckPacket { AssignedClientIdentifier.Length: > 0 } connAck:
                {
                    _clientId = connAck.AssignedClientIdentifier;
                    return null;
                }

            case MqttPublishPacket publish:
                {
                    var aliases = direction == MqttPacketFlowDirection.Inbound ? _receivedAliases : _sentAliases;
                    _ = aliases.TryResolve(publish.TopicAlias, publish.Topic ?? string.Empty, out var topic);
                    return topic.Length == 0 ? null : topic;
                }

            default:
                {
                    return null;
                }
        }
    }
}
