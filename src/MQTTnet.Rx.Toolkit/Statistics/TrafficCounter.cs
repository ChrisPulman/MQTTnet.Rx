// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.Statistics;

/// <summary>Counts the messages observed at one place. Members must be used under a common lock.</summary>
/// <param name="maximumTopics">The largest number of listed topics.</param>
internal sealed class TrafficCounter(int maximumTopics)
{
    /// <summary>The number of seconds shown in the charts.</summary>
    internal const int HistorySeconds = 300;

    /// <summary>Stores the rates of the latest minutes.</summary>
    private readonly RateWindow _window = new(HistorySeconds);

    /// <summary>Stores the counters by topic.</summary>
    private readonly Dictionary<string, TopicCounter> _topics = [with(StringComparer.Ordinal)];

    /// <summary>Stores the number of messages.</summary>
    private long _count;

    /// <summary>Stores the sum of all payload sizes.</summary>
    private long _bytes;

    /// <summary>Stores the number of messages on topics that are not listed.</summary>
    private long _unlisted;

    /// <summary>Counts a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="now">The time since the start of the statistics.</param>
    internal void Add(ReceivedMqttMessage message, TimeSpan now)
    {
        _count++;
        _bytes += message.PayloadBytes;
        _window.Add((long)now.TotalSeconds, message.PayloadBytes);
        if (_topics.Count >= maximumTopics && !_topics.ContainsKey(message.Topic))
        {
            _unlisted++;
            return;
        }

        ref var topic = ref CollectionsMarshal.GetValueRefOrAddDefault(_topics, message.Topic, out _);
        topic ??= new(message.Topic);
        topic.Add(message, now);
    }

    /// <summary>Reads all counters.</summary>
    /// <param name="now">The time since the start of the statistics.</param>
    /// <param name="silenceLimit">The longest expected silence of a topic, or null to derive it from the usual interval of the topic.</param>
    /// <returns>The traffic.</returns>
    internal TrafficReading Read(TimeSpan now, TimeSpan? silenceLimit)
    {
        var second = (long)now.TotalSeconds;
        var topics = new TopicTraffic[_topics.Count];
        var index = 0;
        foreach (var topic in _topics.Values)
        {
            topics[index] = topic.Read(now, silenceLimit);
            index++;
        }

        var (messageRate, byteRate) = _window.Average(second, TopicCounter.RateSeconds);
        var (messages, bytes) = _window.Read(second);
        return new(_count, _bytes, messageRate, byteRate, _window.PeakMessages, messages, bytes, topics, _unlisted);
    }
}
