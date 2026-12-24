// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies recording, statistics, checks and replay against a broker on the loopback address.</summary>
public sealed class MonitoringBrokerTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The topic of the replayed messages.</summary>
    private const string ReplayTopic = $"replay/{Topic}";

    /// <summary>Limits the broker operations.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Checks that recorded traffic can be exported, opened again and replayed to the broker.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RecordedTrafficIsReplayedAsync()
    {
        const int messages = 20;
        using var timeout = new CancellationTokenSource(Limit);
        using var directory = new TemporaryDirectory();
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var session = new MqttToolkitSessionService(TimeProvider.System);
        await using var context = new ToolkitContext(session, TimeProvider.System, static action => action());
        using var history = new MessageHistoryViewModel(context);
        using var statistics = new StatisticsViewModel(context);
        using var issues = new IssueListViewModel(context);
        using var received = new Recording<ObservedMessage>(session.Messages);
        await session.ConnectAsync(broker.CreateOptions().Build(), timeout.Token);
        await session.SubscribeAsync(new SubscriptionViewModel { TopicFilter = "#", QualityOfService = MqttQualityOfServiceLevel.ExactlyOnce }, timeout.Token);
        for (var number = 0; number < messages; number++)
        {
            await session.PublishAsync(CreateMessage(number == messages - 1 ? "{" : $"{{\"value\":{number}}}"), timeout.Token);
        }

        _ = await received.WaitForAsync(static message => message.Message.Payload == "{", timeout.Token);
        history.Refresh();
        statistics.Refresh();
        issues.Refresh();
        await Assert.That(history.Rows).Count().IsEqualTo(messages);
        await Assert.That(statistics.Rows[0].Data.Count).IsEqualTo(messages);
        await Assert.That(issues.Rows).Count().IsEqualTo(1);
        history.Files = new FakeFilePicker(directory.CreateFilePath("traffic.jsonl"));
        await history.ExportCaptureCommand.Execute().FirstAsync();
        await history.OpenCaptureCommand.Execute().FirstAsync();
        history.Replay.TopicPrefix = "replay/";
        history.Replay.Speed = history.Replay.Speeds[^1];
        await history.StartReplayCommand.Execute().FirstAsync();
        await Assert.That(history.Replay.Status).IsEqualTo("The replay has ended. 20 of 20 messages were sent.");
        _ = await received.WaitForAsync(static message => message.Message is { Topic: ReplayTopic, Payload: "{" }, timeout.Token);
        List<string> original = [];
        List<string> replayed = [];
        foreach (var message in received.Items)
        {
            (message.Message.Topic == Topic ? original : replayed).Add($"{message.Message.Payload} {message.Message.QualityOfService}");
        }

        await Assert.That(replayed).IsEquivalentTo(original, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await session.DisconnectAsync(timeout.Token);
    }

    /// <summary>Creates a message that must arrive exactly once.</summary>
    /// <param name="payload">The payload text.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage CreateMessage(string payload) => new MqttApplicationMessageBuilder()
        .WithTopic(Topic)
        .WithPayload(payload)
        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.ExactlyOnce)
        .Build();
}
