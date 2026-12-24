// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using MQTTnet.Packets;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Packets;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Finds messages that a broker delivers more than once, because several subscriptions match the topic. Callers must not use it concurrently.</summary>
/// <param name="subscriptions">The subscriptions of the Toolkit client.</param>
internal sealed class OverlapDetector(SubscriptionRegistry subscriptions)
{
    /// <summary>The number of latest messages that are compared.</summary>
    private const int Capacity = 32;

    /// <summary>The longest time between two copies of one message.</summary>
    private static readonly TimeSpan MaximumDistance = TimeSpan.FromMilliseconds(100);

    /// <summary>Stores the latest messages, starting with the oldest.</summary>
    private readonly Queue<PacketEntry> _latest = [];

    /// <summary>Checks a received message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The matching topic filters when the message is probably a copy, or null.</returns>
    internal string? Check(PacketEntry message)
    {
        var isCopy = false;
        foreach (var earlier in _latest)
        {
            isCopy |= IsCopy(earlier, message);
        }

        _latest.Enqueue(message);
        if (_latest.Count > Capacity)
        {
            _ = _latest.Dequeue();
        }

        return isCopy ? FindFilters(message.Topic) : null;
    }

    /// <summary>Determines whether two messages have the same content and arrived together.</summary>
    /// <param name="earlier">The earlier message.</param>
    /// <param name="message">The later message.</param>
    /// <returns><see langword="true"/> when the messages can be copies.</returns>
    private static bool IsCopy(PacketEntry earlier, PacketEntry message) =>
        string.Equals(earlier.Topic, message.Topic, StringComparison.Ordinal)
        && message.Timestamp - earlier.Timestamp <= MaximumDistance
        && earlier.PayloadLength == message.PayloadLength
        && earlier.Packet is MqttPublishPacket first
        && message.Packet is MqttPublishPacket second
        && first.Payload.ToArray().AsSpan().SequenceEqual(second.Payload.ToArray());

    /// <summary>Lists the active topic filters that match a topic.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The filters, or null when fewer than two match.</returns>
    private string? FindFilters(string topic)
    {
        List<string> filters = [];
        foreach (var entry in subscriptions.Entries)
        {
            if (entry.State == SubscriptionState.Active && TopicMatching.IsMatch(topic, entry.Request.TopicFilter))
            {
                filters.Add(entry.Request.TopicFilter);
            }
        }

        return filters.Count > 1 ? string.Join(" and ", filters) : null;
    }
}
