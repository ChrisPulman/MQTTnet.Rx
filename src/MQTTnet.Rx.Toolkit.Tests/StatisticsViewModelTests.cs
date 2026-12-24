// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Statistics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the statistics shown to the user.</summary>
public sealed class StatisticsViewModelTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The other topic used by the tests.</summary>
    private const string OtherTopic = "plant/other";

    /// <summary>Checks that rows are reused, filtered and explained.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TopicsAreListedAsync()
    {
        const int seconds = 60;
        var clock = new ManualTimeProvider();
        var session = new FakeToolkitSession();
        await using var context = new ToolkitContext(session, clock, static action => action());
        using var statistics = new StatisticsViewModel(context);
        await Assert.That(statistics.EmptyNote).StartsWith("The Toolkit client has not received a message yet.");
        statistics.Origin = statistics.Origins[1];
        await Assert.That(statistics.EmptyNote).IsEqualTo("The embedded broker has not received a message yet.");
        statistics.Origin = statistics.Origins[0];
        session.Outputs.ReportMessage(MessageSamples.Observe(Topic, "1"));
        clock.Advance(TimeSpan.FromSeconds(1));
        statistics.Refresh();
        var row = statistics.Rows[0];
        statistics.Selected = row;
        await Assert.That(statistics.MessageRate).IsEqualTo("1 messages/s");
        await Assert.That(statistics.ByteRate).IsEqualTo("1 B/s");
        await Assert.That(statistics.Totals).IsEqualTo("1 messages with 1 B of payload. Highest: 1 messages in one second.");
        await Assert.That(statistics.EmptyNote).IsEmpty();
        clock.Advance(TimeSpan.FromSeconds(seconds));
        session.Outputs.ReportMessage(MessageSamples.Observe(OtherTopic, "2"));
        session.Outputs.ReportMessage(MessageSamples.FromBroker(MessageSamples.Create(OtherTopic, "2")));
        statistics.SilenceLimit = seconds;
        await Assert.That(statistics.Rows).Count().IsEqualTo(1 + 1);
        await Assert.That(statistics.Rows[0]).IsSameReferenceAs(row);
        await Assert.That(statistics.Summary).IsEqualTo("2 of 2 topics shown, 1 silent.");
        statistics.ShowsSilentOnly = true;
        await Assert.That(statistics.Rows).Count().IsEqualTo(1);
        await Assert.That(row.Data.SilenceText).IsEqualTo("1 min 1 s");
        statistics.TopicFilter = OtherTopic;
        await Assert.That(statistics.EmptyNote).IsEqualTo("No topic matches the filter.");
        statistics.ShowsSilentOnly = false;
        await Assert.That(statistics.Rows[0].Data.Topic).IsEqualTo(OtherTopic);
        await statistics.ResetCommand.Execute().FirstAsync();
        await Assert.That(statistics.Rows).IsEmpty();
        await Assert.That(statistics.MessageHistory).DoesNotContain(1);
        await Assert.That(statistics.ByteHistory).DoesNotContain(1);
    }

    /// <summary>Checks that a full table is explained while the totals stay correct.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FullTableIsExplainedAsync()
    {
        var session = new FakeToolkitSession();
        await using var context = new ToolkitContext(session, new ManualTimeProvider(), static action => action());
        using var statistics = new StatisticsViewModel(context);
        var message = MessageSamples.Create(Topic, "1");
        for (var index = 0; index <= TrafficStatistics.DefaultMaximumTopics; index++)
        {
            session.Outputs.ReportMessage(new(message with { Topic = $"{index}" }, MessageOrigin.Client, null, null));
        }

        statistics.TopicFilter = "$none";
        await Assert.That(statistics.Rows).IsEmpty();
        await Assert.That(statistics.Summary).EndsWith("The table is full. 1 messages on other topics are only part of the totals.");
    }
}
