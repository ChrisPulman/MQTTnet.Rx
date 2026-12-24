// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Protocol;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Creates the entries of the packet monitor and numbers them.</summary>
internal sealed class PacketEntryFactory
{
    /// <summary>Stores the number of the latest entry.</summary>
    private long _sequence;

    /// <summary>Creates an entry.</summary>
    /// <param name="source">The place and time of the observation.</param>
    /// <param name="type">The packet type.</param>
    /// <param name="name">The packet name.</param>
    /// <param name="packet">The packet, which the entry may keep, or null when it could not be decoded.</param>
    /// <param name="length">The packet size, when known.</param>
    /// <returns>The entry.</returns>
    internal PacketEntry Create(PacketSource source, MqttControlPacketType type, string name, MqttPacket? packet, int? length)
    {
        var (topic, qualityOfService) = Summarize(packet);
        var payloadLength = packet is MqttPublishPacket publish ? publish.Payload.Length : 0;
        return new()
        {
            Sequence = Interlocked.Increment(ref _sequence),
            Timestamp = source.Timestamp,
            Origin = source.Origin,
            Direction = source.Direction,
            ClientId = source.ClientId,
            PacketType = type,
            Name = name,
            PacketIdentifier = packet is MqttPacketWithIdentifier { PacketIdentifier: > 0 } identified ? identified.PacketIdentifier : null,
            Length = length,
            Topic = source.Topic ?? topic,
            QualityOfService = qualityOfService,
            Reason = packet is null ? null : PacketReasons.Read(packet),
            PayloadLength = payloadLength,
            Packet = length - payloadLength > PacketEntry.MaximumBytes ? null : Shorten(packet, source.IsShared),
            Raw = source.Raw,
            DecodeError = source.DecodeError,
        };
    }

    /// <summary>Limits the kept payload of a message.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="isShared">Whether other observers use the same packet, so that it must not be changed.</param>
    /// <returns>The packet to keep.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttPacket? Shorten(MqttPacket? packet, bool isShared) =>
        packet is MqttPublishPacket publish && (isShared || publish.Payload.Length > PacketEntry.MaximumBytes) ? Copy(publish) : packet;

    /// <summary>Copies a message with a limited payload.</summary>
    /// <param name="publish">The packet to copy.</param>
    /// <returns>The copy.</returns>
    private static MqttPublishPacket Copy(MqttPublishPacket publish) =>
        new()
        {
            PacketIdentifier = publish.PacketIdentifier,
            Topic = publish.Topic,
            Payload = new(publish.Payload.Slice(0, Math.Min(publish.Payload.Length, PacketEntry.MaximumBytes)).ToArray()),
            QualityOfServiceLevel = publish.QualityOfServiceLevel,
            Dup = publish.Dup,
            Retain = publish.Retain,
            TopicAlias = publish.TopicAlias,
            ContentType = publish.ContentType,
            CorrelationData = publish.CorrelationData,
            MessageExpiryInterval = publish.MessageExpiryInterval,
            PayloadFormatIndicator = publish.PayloadFormatIndicator,
            ResponseTopic = publish.ResponseTopic,
            SubscriptionIdentifiers = publish.SubscriptionIdentifiers,
            UserProperties = publish.UserProperties,
        };

    /// <summary>Gets the texts of the topic and quality of service columns.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The texts, which are empty for packets without a topic.</returns>
    private static (string Topic, string QualityOfService) Summarize(MqttPacket? packet)
    {
        switch (packet)
        {
            case MqttPublishPacket publish:
                {
                    var topic = string.IsNullOrEmpty(publish.Topic) ? $"(topic alias {publish.TopicAlias})" : publish.Topic;
                    return (topic, FormatLevel(publish.QualityOfServiceLevel));
                }

            case MqttSubscribePacket subscribe:
                {
                    return (
                        string.Join(", ", subscribe.TopicFilters.ConvertAll(static filter => filter.Topic)),
                        string.Join(", ", subscribe.TopicFilters.ConvertAll(static filter => FormatLevel(filter.QualityOfServiceLevel))));
                }

            case MqttUnsubscribePacket unsubscribe:
                {
                    return (string.Join(", ", unsubscribe.TopicFilters), string.Empty);
                }

            default:
                {
                    return (string.Empty, string.Empty);
                }
        }
    }

    /// <summary>Formats a quality of service level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The number of the level.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatLevel(MqttQualityOfServiceLevel level) => ((int)level).ToString(CultureInfo.InvariantCulture);
}
