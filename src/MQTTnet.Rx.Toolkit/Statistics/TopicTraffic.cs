// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Statistics;

/// <summary>The traffic of one topic at the time of a reading.</summary>
/// <param name="Topic">The topic.</param>
/// <param name="Count">The number of messages.</param>
/// <param name="Rate">The messages per second during the last seconds.</param>
/// <param name="Interval">The usual time between two messages, or null while there are too few messages to tell.</param>
/// <param name="LastSize">The payload size of the newest message.</param>
/// <param name="AverageSize">The average payload size.</param>
/// <param name="MaximumSize">The largest payload size.</param>
/// <param name="LastValue">The start of the newest payload.</param>
/// <param name="LastSeen">When the newest message arrived.</param>
/// <param name="Silence">The time since the newest message, when the topic is silent for longer than expected; otherwise null.</param>
internal sealed record TopicTraffic(
    string Topic,
    long Count,
    double Rate,
    TimeSpan? Interval,
    long LastSize,
    double AverageSize,
    long MaximumSize,
    string LastValue,
    DateTimeOffset LastSeen,
    TimeSpan? Silence)
{
    /// <summary>Gets the usual time between two messages for display.</summary>
    public string IntervalText => Interval is { } interval ? RateText.FormatTime(interval) : string.Empty;

    /// <summary>Gets a value indicating whether the topic is silent for longer than expected.</summary>
    public bool IsSilent => Silence is not null;

    /// <summary>Gets the rate for display.</summary>
    public string RateDisplay => RateText.FormatCount(Rate);

    /// <summary>Gets the time without messages for display, or an empty text while the topic is active.</summary>
    public string SilenceText => Silence is { } silence ? RateText.FormatTime(silence) : string.Empty;
}
