// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the message list, its filter and its pause.</summary>
public sealed class MessageHistoryViewModelTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The topic of messages that a filter hides.</summary>
    private const string OtherTopic = "plant/other";

    /// <summary>The smallest number of recorded messages.</summary>
    private const int SmallestCapacity = 100;

    /// <summary>Checks that new messages are listed first and that a selected message stays selected.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task NewMessagesKeepSelectionAsync()
    {
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        await Assert.That(history.EmptyNote).StartsWith("No messages yet.");
        Receive(host, Topic, 1);
        history.Refresh();
        await Assert.That(history.Selected).IsNull();
        await Assert.That(history.EmptyNote).IsEmpty();
        history.Selected = history.Rows[0];
        await Assert.That(history.Details.Content).IsEqualTo("1");
        Receive(host, Topic, 1 + 1);
        history.Refresh();
        await Assert.That(history.Rows).Count().IsEqualTo(1 + 1);
        await Assert.That(history.Rows[0].Message.Payload).IsEqualTo("2");
        await Assert.That(history.Selected).IsSameReferenceAs(history.Rows[1]);
        await Assert.That(history.Summary).IsEqualTo("2 of 2 messages shown");
    }

    /// <summary>Checks that every condition is applied to earlier and later messages and that hidden messages are kept.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FilterHidesMessagesAsync()
    {
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        Receive(host, Topic, 1);
        host.Session.Outputs.ReportMessage(MessageSamples.FromBroker(MessageSamples.Create("plant/state", "RUN"u8.ToArray(), static message =>
        {
            message.Retain = true;
            message.QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce;
        })));
        history.Refresh();
        history.Selected = history.Rows[1];
        history.Filter.Topic = "plant/state";
        history.Filter.Text = " run ";
        history.Filter.Client = "press";
        history.Filter.QualityOfService = history.Filter.QualityOfServiceChoices[1 + 1];
        history.Filter.Retain = history.Filter.RetainChoices[1];
        history.Filter.Origin = history.Filter.OriginChoices[1 + 1];
        Receive(host, Topic, 1 + 1);
        history.Refresh();
        await Assert.That(history.Rows).Count().IsEqualTo(1);
        await Assert.That(history.Selected).IsNull();
        await Assert.That(history.Details.HasMessage).IsTrue();
        await Assert.That(history.Summary).IsEqualTo("1 of 3 messages shown");
        history.Filter.Text = "stop";
        await Assert.That(history.EmptyNote).IsEqualTo("No message matches the filter.");
        history.Filter.Topic = "plant/#/state";
        await Assert.That(history.EmptyNote).StartsWith("The topic filter is not valid.");
        await host.Model.History.ClearFilterCommand.Execute().FirstAsync();
        await Assert.That(history.Rows).Count().IsEqualTo(1 + 1 + 1);
        await Assert.That(history.Filter.Topic).IsEmpty();
    }

    /// <summary>Checks that a paused list keeps its rows while new messages are recorded and counted.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PauseKeepsCountingAsync()
    {
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        Receive(host, Topic, 1);
        history.Refresh();
        history.IsPaused = true;
        history.IsPaused = true;
        Receive(host, Topic, 1 + 1);
        Receive(host, OtherTopic, 1);
        history.Refresh();
        await Assert.That(history.Rows).Count().IsEqualTo(1);
        await Assert.That(history.Summary).IsEqualTo("1 of 1 messages shown");
        await Assert.That(history.SourceNote).IsEqualTo("The list is paused. New messages recorded since then: 2.");
        history.Filter.Topic = "other";
        await Assert.That(history.Rows).IsEmpty();
        history.Filter.Topic = string.Empty;
        history.IsPaused = false;
        await Assert.That(history.Rows).Count().IsEqualTo(1 + 1 + 1);
        await Assert.That(history.SourceNote).IsEmpty();
        history.IsPaused = true;
        await history.ClearCommand.Execute().FirstAsync();
        await Assert.That(history.IsPaused).IsTrue();
        await Assert.That(history.Rows).IsEmpty();
        Receive(host, Topic, 1);
        history.Refresh();
        await Assert.That(history.SourceNote).IsEqualTo("The list is paused. New messages recorded since then: 1.");
    }

    /// <summary>Checks that the oldest rows leave the list, with and without a replacement of the whole list.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FullHistoryDropsOldestRowsAsync()
    {
        const int few = 3;
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        history.Capacity = 1;
        await Assert.That(history.Capacity).IsEqualTo(SmallestCapacity);
        history.Capacity = int.MaxValue;
        await Assert.That(history.Capacity).IsEqualTo(history.MaximumCapacity);
        history.Capacity = SmallestCapacity;
        for (var number = 1; number <= SmallestCapacity; number++)
        {
            Receive(host, Topic, number);
        }

        history.Refresh();
        await Assert.That(history.Rows).Count().IsEqualTo(SmallestCapacity);
        history.Selected = history.Rows[^1];
        for (var number = 1; number <= few; number++)
        {
            Receive(host, Topic, number);
        }

        history.Refresh();
        await Assert.That(history.Rows).Count().IsEqualTo(SmallestCapacity);
        await Assert.That(history.Rows[^1].Number).IsEqualTo(few + 1);
        await Assert.That(history.Selected).IsNull();
        await Assert.That(history.Summary).IsEqualTo("100 of 100 messages shown. 103 were received, and the oldest 3 were removed.");
        history.Filter.Text = "1";
        history.Filter.Text = "100";
        Receive(host, OtherTopic, 0);
        for (var number = 1; number < SmallestCapacity; number++)
        {
            Receive(host, Topic, 0);
        }

        history.Refresh();
        await Assert.That(history.Rows).IsEmpty();
    }

    /// <summary>Checks that many expired rows are replaced at once even when few new messages match.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ManyExpiredRowsAreReplacedAsync()
    {
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        history.Capacity = SmallestCapacity;
        for (var number = 0; number < SmallestCapacity; number++)
        {
            Receive(host, Topic, number);
        }

        history.Filter.Topic = Topic;
        history.Selected = history.Rows[0];
        for (var number = 0; number < SmallestCapacity - 1; number++)
        {
            Receive(host, OtherTopic, number);
        }

        history.Refresh();
        await Assert.That(history.Rows).Count().IsEqualTo(1);
        await Assert.That(history.Rows[0]).IsSameReferenceAs(history.Selected);
    }

    /// <summary>Lets the client receive a message.</summary>
    /// <param name="host">The view model and its session.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload number.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Receive(ToolkitModelHost host, string topic, int payload) =>
        host.Session.Outputs.ReportMessage(MessageSamples.Observe(topic, $"{payload}"));
}
