// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.MessageHistory;

namespace MQTTnet.Rx.Toolkit.Statistics;

/// <summary>Counts the messages of one topic. Members must be used under a common lock.</summary>
/// <param name="topic">The topic.</param>
internal sealed class TopicCounter(string topic)
{
    /// <summary>The number of seconds used for the rate.</summary>
    internal const int RateSeconds = 10;

    /// <summary>The number of usual intervals without a message after which a topic counts as silent.</summary>
    internal const int SilentIntervals = 3;

    /// <summary>The number of measured intervals needed to know the usual one.</summary>
    internal const int MinimumIntervals = 3;

    /// <summary>The weight of the newest interval in the usual interval.</summary>
    private const double NewestWeight = 0.2;

    /// <summary>The shortest silence that is reported without a limit set by the user.</summary>
    private static readonly TimeSpan ShortestSilence = TimeSpan.FromSeconds(5);

    /// <summary>Stores the messages of the latest seconds.</summary>
    private readonly RateWindow _window = new(RateSeconds);

    /// <summary>Stores the number of messages.</summary>
    private long _count;

    /// <summary>Stores the sum of all payload sizes.</summary>
    private long _bytes;

    /// <summary>Stores the largest payload size.</summary>
    private long _maximumSize;

    /// <summary>Stores the number of measured intervals.</summary>
    private long _intervals;

    /// <summary>Stores the usual time between two messages.</summary>
    private TimeSpan _usualInterval;

    /// <summary>Stores when the newest message arrived, since the start of the statistics.</summary>
    private TimeSpan _lastArrival;

    /// <summary>Stores whether the next interval starts with a message that the broker had stored.</summary>
    private bool _isLastStored;

    /// <summary>Stores the payload size of the newest message.</summary>
    private long _lastSize;

    /// <summary>Stores the start of the newest payload.</summary>
    private string _lastValue = string.Empty;

    /// <summary>Stores when the newest message arrived, as shown to the user.</summary>
    private DateTimeOffset _lastSeen;

    /// <summary>Counts a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="now">The time since the start of the statistics.</param>
    internal void Add(ReceivedMqttMessage message, TimeSpan now)
    {
        // A stored message is delivered when the client subscribes, so its arrival tells nothing about the publisher.
        if (_count > 0 && !_isLastStored)
        {
            var interval = now - _lastArrival;
            _usualInterval = _intervals == 0 ? interval : (_usualInterval * (1 - NewestWeight)) + (interval * NewestWeight);
            _intervals++;
        }

        _isLastStored = _count == 0 && message.Retain;
        _count++;
        _bytes += message.PayloadBytes;
        _maximumSize = Math.Max(_maximumSize, message.PayloadBytes);
        _lastArrival = now;
        _lastSize = message.PayloadBytes;
        _lastValue = PayloadPreview.Create(message.Payload);
        _lastSeen = message.Timestamp;
        _window.Add((long)now.TotalSeconds, message.PayloadBytes);
    }

    /// <summary>Reads the counters. At least one message must have been counted.</summary>
    /// <param name="now">The time since the start of the statistics.</param>
    /// <param name="silenceLimit">The longest expected silence, or null to derive it from the usual interval.</param>
    /// <returns>The traffic of the topic.</returns>
    internal TopicTraffic Read(TimeSpan now, TimeSpan? silenceLimit)
    {
        var silence = now - _lastArrival;
        TimeSpan? interval = _intervals < MinimumIntervals ? null : _usualInterval;
        var limit = silenceLimit ?? (interval is { } usual ? Max(usual * SilentIntervals, ShortestSilence) : TimeSpan.MaxValue);
        return new(
            topic,
            _count,
            _window.Average((long)now.TotalSeconds, RateSeconds).Messages,
            interval,
            _lastSize,
            (double)_bytes / _count,
            _maximumSize,
            _lastValue,
            _lastSeen,
            silence > limit ? silence : null);
    }

    /// <summary>Returns the longer of two times.</summary>
    /// <param name="x">The first time.</param>
    /// <param name="y">The second time.</param>
    /// <returns>The longer time.</returns>
    private static TimeSpan Max(TimeSpan x, TimeSpan y) => x > y ? x : y;
}
