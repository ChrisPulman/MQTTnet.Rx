// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Statistics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the counted traffic against a clock controlled by the test.</summary>
public sealed class TrafficStatisticsTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The time between two messages.</summary>
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    /// <summary>Checks counts, rates, sizes and the history of a regular publisher.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RegularTrafficIsMeasuredAsync()
    {
        const int seconds = 20;
        const int large = 4;
        const int bytes = (seconds - 1) + large;
        var clock = new ManualTimeProvider();
        var statistics = new TrafficStatistics(clock, TrafficStatistics.DefaultMaximumTopics);
        var empty = statistics.Read(MessageOrigin.Client, null);
        await Assert.That(empty.MessageRate).IsEqualTo(0);
        await Assert.That(empty.MessageHistory).Count().IsEqualTo(TrafficCounter.HistorySeconds);
        await Assert.That(empty.Topics).IsEmpty();
        for (var second = 0; second < seconds; second++)
        {
            statistics.Add(MessageSamples.Observe(Topic, second == 0 ? "1234" : "5"));
            clock.Advance(Second);
        }

        var reading = statistics.Read(MessageOrigin.Client, null);
        await Assert.That(reading.Count).IsEqualTo(seconds);
        await Assert.That(reading.Bytes).IsEqualTo(bytes);
        await Assert.That(reading.MessageRate).IsEqualTo(1);
        await Assert.That(reading.ByteRate).IsEqualTo(1);
        await Assert.That(reading.PeakMessages).IsEqualTo(1);
        await Assert.That(reading.MessageHistory[^1]).IsEqualTo(1);
        await Assert.That(reading.MessageHistory[^seconds]).IsEqualTo(1);
        await Assert.That(reading.ByteHistory[^seconds]).IsEqualTo(large);
        await Assert.That(reading.MessageHistory[^(seconds + 1)]).IsEqualTo(0);
        var topic = reading.Topics[0];
        await Assert.That(topic).IsEqualTo(
            new(Topic, seconds, 1, Second, 1, (double)bytes / seconds, large, "5", MessageSamples.Time, null));
        await Assert.That(topic.IntervalText).IsEqualTo("1 s");
        await Assert.That(topic.RateDisplay).IsEqualTo("1");
        await Assert.That(topic.SilenceText).IsEmpty();
        clock.Advance(TimeSpan.FromSeconds(TrafficCounter.HistorySeconds + seconds));
        reading = statistics.Read(MessageOrigin.Client, null);
        await Assert.That(reading.MessageRate).IsEqualTo(0);
        await Assert.That(reading.MessageHistory).DoesNotContain(1);
        await Assert.That(reading.PeakMessages).IsEqualTo(1);
    }

    /// <summary>Checks that a topic counts as silent when it misses its own interval or the limit of the user.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SilentTopicIsFoundAsync()
    {
        const int interval = 4;
        const int limit = interval * TopicCounter.SilentIntervals;
        var clock = new ManualTimeProvider();
        var statistics = new TrafficStatistics(clock, TrafficStatistics.DefaultMaximumTopics);
        statistics.Add(MessageSamples.Observe(Topic, "1"));
        clock.Advance(TimeSpan.FromHours(1));
        await Assert.That(ReadTopic(null).IsSilent).IsFalse();
        await Assert.That(ReadTopic(null).IntervalText).IsEmpty();
        await Assert.That(ReadTopic(TimeSpan.FromMinutes(1)).Silence).IsEqualTo(TimeSpan.FromHours(1));
        statistics.Reset();
        for (var count = 0; count <= TopicCounter.MinimumIntervals; count++)
        {
            statistics.Add(MessageSamples.Observe(Topic, "1"));
            clock.Advance(TimeSpan.FromSeconds(interval));
        }

        clock.Advance(TimeSpan.FromSeconds(limit - interval));
        await Assert.That(ReadTopic(null).IsSilent).IsFalse();
        clock.Advance(Second);
        var topic = ReadTopic(null);
        await Assert.That(topic.Silence).IsEqualTo(TimeSpan.FromSeconds(limit + 1));
        await Assert.That(topic.SilenceText).IsEqualTo("13 s");
        await Assert.That(ReadTopic(TimeSpan.FromMinutes(1)).IsSilent).IsFalse();

        TopicTraffic ReadTopic(TimeSpan? silenceLimit) => statistics.Read(MessageOrigin.Client, silenceLimit).Topics[0];
    }

    /// <summary>Checks that fast topics are not reported during a short pause.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ShortPauseIsNotSilenceAsync()
    {
        var clock = new ManualTimeProvider();
        var statistics = new TrafficStatistics(clock, TrafficStatistics.DefaultMaximumTopics);
        for (var count = 0; count <= TopicCounter.MinimumIntervals; count++)
        {
            statistics.Add(MessageSamples.Observe(Topic, "1"));
            clock.Advance(TimeSpan.FromMilliseconds(1));
        }

        clock.Advance(Second);
        await Assert.That(statistics.Read(MessageOrigin.Client, null).Topics[0].IsSilent).IsFalse();
        clock.Advance(TimeSpan.FromMinutes(1));
        await Assert.That(statistics.Read(MessageOrigin.Client, null).Topics[0].IsSilent).IsTrue();
    }

    /// <summary>Checks that the delivery of a stored message does not change the measured interval.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task StoredMessageDoesNotChangeIntervalAsync()
    {
        var clock = new ManualTimeProvider();
        var statistics = new TrafficStatistics(clock, TrafficStatistics.DefaultMaximumTopics);
        statistics.Add(MessageSamples.FromClient(MessageSamples.Create(Topic, "1"u8.ToArray(), static message => message.Retain = true)));
        clock.Advance(TimeSpan.FromHours(1));
        for (var count = 0; count <= TopicCounter.MinimumIntervals; count++)
        {
            statistics.Add(MessageSamples.Observe(Topic, "1"));
            clock.Advance(Second);
        }

        await Assert.That(statistics.Read(MessageOrigin.Client, null).Topics[0].Interval).IsEqualTo(Second);
    }

    /// <summary>Checks that both places are counted separately and that the number of topics is limited.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PlacesAndLimitsAreSeparateAsync()
    {
        const int messages = 3;
        var clock = new ManualTimeProvider();
        var statistics = new TrafficStatistics(clock, 1);
        var message = MessageSamples.Create(Topic, "1");
        statistics.Add(MessageSamples.FromClient(message));
        statistics.Add(MessageSamples.FromBroker(message));
        statistics.Add(MessageSamples.FromBroker(message with { Topic = "plant/other" }));
        statistics.Add(MessageSamples.FromBroker(message));
        await Assert.That(statistics.Read(MessageOrigin.Client, null).Count).IsEqualTo(1);
        await Assert.That(statistics.Read(MessageOrigin.Client, null).UnlistedCount).IsEqualTo(0);
        var broker = statistics.Read(MessageOrigin.Broker, null);
        await Assert.That(broker.Count).IsEqualTo(messages);
        await Assert.That(broker.UnlistedCount).IsEqualTo(1);
        await Assert.That(broker.Topics).Count().IsEqualTo(1);
        await Assert.That(broker.Topics[0].Count).IsEqualTo(messages - 1);
        statistics.Reset();
        await Assert.That(statistics.Read(MessageOrigin.Broker, null).Count).IsEqualTo(0);
    }
}
