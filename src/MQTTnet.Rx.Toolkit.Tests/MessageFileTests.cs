// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Formatter;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the export, the capture and the replay of the message list.</summary>
public sealed class MessageFileTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The source of the file entries in the log.</summary>
    private const string FileSource = "Messages";

    /// <summary>The source of the replay entries in the log.</summary>
    private const string ReplaySource = "Replay";

    /// <summary>Limits the wait for a replay.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Checks that the listed messages are exported and that an opened capture replaces the live list.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CaptureIsExportedAndOpenedAsync()
    {
        using var directory = new TemporaryDirectory();
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        var files = new FakeFilePicker(directory.CreateFilePath("traffic.jsonl"));
        history.Files = files;
        Receive(host, "1");
        Receive(host, "2");
        history.Refresh();
        await history.ExportCaptureCommand.Execute().FirstAsync();
        await Assert.That(history.FileStatus).IsEqualTo("Messages exported to traffic.jsonl: 2.");
        await Assert.That(files.Suggestions[^1]).StartsWith("mqtt-messages-").And.EndsWith(".jsonl");
        Receive(host, "3");
        await history.OpenCaptureCommand.Execute().FirstAsync();
        history.Refresh();
        await Assert.That(history.IsCaptureOpen).IsTrue();
        await Assert.That(history.Rows).Count().IsEqualTo(1 + 1);
        await Assert.That(history.Rows[0].Message.Payload).IsEqualTo("2");
        await Assert.That(history.Summary).IsEqualTo("2 of 2 messages shown");
        await Assert.That(history.SourceNote).IsEqualTo("Capture traffic.jsonl. Live messages are still recorded.");
        await Assert.That(host.FindLog(FileSource)[0]).IsEqualTo("Messages read from traffic.jsonl: 2.");
        history.Files = new FakeFilePicker(directory.CreateFilePath("traffic.csv"));
        await history.ExportCsvCommand.Execute().FirstAsync();
        await Assert.That(await File.ReadAllTextAsync(directory.CreateFilePath("traffic.csv"))).StartsWith(CsvExport.Header);
        await history.CloseCaptureCommand.Execute().FirstAsync();
        await Assert.That(history.IsCaptureOpen).IsFalse();
        await Assert.That(history.Rows).Count().IsEqualTo(1 + 1 + 1);
    }

    /// <summary>Checks that broken lines of a capture are explained.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BrokenCaptureIsExplainedAsync()
    {
        using var directory = new TemporaryDirectory();
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        var path = directory.CreateFilePath("broken.jsonl");
        await File.WriteAllTextAsync(path, "text\n");
        history.Files = new FakeFilePicker(path);
        await history.OpenCaptureCommand.Execute().FirstAsync();
        await Assert.That(history.SourceNote).StartsWith("Capture broken.jsonl. Live messages are still recorded. Unreadable lines: 1. Line 1:");
        history.Capacity = history.MaximumCapacity;
        await WriteLinesAsync(path, history.MaximumCapacity + 1);
        await history.OpenCaptureCommand.Execute().FirstAsync();
        await Assert.That(history.SourceNote).EndsWith("The file contains more messages than fit into memory; only the first ones were read.");
    }

    /// <summary>Checks that nothing happens without a dialog or after its cancellation, and that a failure is shown.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailedFileOperationsAreShownAsync()
    {
        using var directory = new TemporaryDirectory();
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        await history.OpenCaptureCommand.Execute().FirstAsync();
        history.Files = new FakeFilePicker(null);
        await history.OpenCaptureCommand.Execute().FirstAsync();
        await history.ExportCsvCommand.Execute().FirstAsync();
        await Assert.That(history.FileStatus).IsEmpty();
        await Assert.That(host.FindLog(FileSource)).IsEmpty();
        history.Files = new FakeFilePicker(Path.Combine(directory.Path, "missing", "traffic.jsonl"));
        await history.OpenCaptureCommand.Execute().FirstAsync();
        await Assert.That(history.IsCaptureOpen).IsFalse();
        await Assert.That(history.FileStatus).StartsWith("Open capture failed.");
        await Assert.That(host.FindLog(FileSource)).Count().IsEqualTo(1);
        await history.ExportCaptureCommand.Execute().FirstAsync();
        await Assert.That(history.FileStatus).StartsWith("Export failed.");
    }

    /// <summary>Checks that the listed messages are published in their original order with the options of the user.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ListedMessagesAreReplayedAsync()
    {
        await using var host = new ToolkitModelHost();
        host.Session.LastConnect = new(MessageSamples.Time, LoopbackBroker.CreateOptions(1).WithProtocolVersion(MqttProtocolVersion.V311).Build(), new());
        var history = host.Model.History;
        history.Replay.TopicPrefix = "replay/";
        history.Replay.KeepsRetain = false;
        history.Replay.Speed = history.Replay.Speeds[^1];
        await Assert.That(history.Replay.Speed.ToString()).IsEqualTo("Without pauses");
        Receive(host, "1");
        Receive(host, "2");
        history.Refresh();
        await history.StartReplayCommand.Execute().FirstAsync();
        await Assert.That(host.Session.Published.Items).Count().IsEqualTo(1 + 1);
        await Assert.That(host.Session.Published.Last.Topic).IsEqualTo($"replay/{Topic}");
        await Assert.That(host.Session.Published.Last.ConvertPayloadToString()).IsEqualTo("2");
        await Assert.That(history.Replay.Status).IsEqualTo("The replay has ended. 2 of 2 messages were sent.");
        await Assert.That(history.Replay.IsRunning).IsFalse();
        host.Session.OnCall = static (_, _) => Task.FromException(new InvalidOperationException("Not connected."));
        await history.StartReplayCommand.Execute().FirstAsync();
        await Assert.That(history.Replay.Status).IsEqualTo("The replay has ended. 0 of 2 messages were sent. 2 failed. Not connected.");
        await Assert.That(host.Model.LogEntries[0].Level).IsEqualTo(ToolkitLogLevel.Warning);
    }

    /// <summary>Checks the progress of a replay, a second start and the end of a replay by the user.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ReplayCanBeStoppedAsync()
    {
        const int pause = 5;
        using var timeout = new CancellationTokenSource(Limit);
        var clock = new ManualTimeProvider();
        await using var context = new ToolkitContext(new FakeToolkitSession(), clock, static action => action());
        using var replay = new ReplayViewModel(context);
        replay.Stop();
        replay.Refresh();
        await Assert.That(replay.Status).IsEmpty();
        var first = MessageSamples.Create(Topic, "1");
        StoredMessage[] messages =
        [
            new(1, MessageSamples.FromClient(first)),
            new(1, MessageSamples.FromClient(first with { Timestamp = first.Timestamp.AddMilliseconds(1) })),
            new(1, MessageSamples.FromClient(first with { Timestamp = first.Timestamp.AddSeconds(pause) })),
        ];
        var run = replay.RunAsync(messages);
        await clock.WaitForTimerAsync(TimeSpan.FromMilliseconds(1), timeout.Token);
        replay.Refresh();
        await Assert.That(replay.Status).IsEqualTo("1 of 3 messages sent.");
        clock.Advance(TimeSpan.FromMilliseconds(1));
        await clock.WaitForTimerAsync(TimeSpan.FromSeconds(pause) - TimeSpan.FromMilliseconds(1), timeout.Token);
        replay.Refresh();
        await Assert.That(replay.Status).StartsWith("2 of 3 messages sent. Waiting 5");
        await replay.RunAsync(messages);
        await Assert.That(replay.IsRunning).IsTrue();
        await replay.StopCommand.Execute().FirstAsync();
        await run.WaitAsync(timeout.Token);
        await Assert.That(replay.IsRunning).IsFalse();
        await Assert.That(replay.Status).IsEqualTo("The replay was stopped after 2 of 3 messages.");
        await Assert.That(context.Log.Entries[0].Source).IsEqualTo(ReplaySource);
    }

    /// <summary>Checks that closing the application or the capture ends a replay.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ClosedCaptureEndsReplayAsync()
    {
        using var timeout = new CancellationTokenSource(Limit);
        await using var host = new ToolkitModelHost();
        host.Session.OnCall = static (_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token);
        var history = host.Model.History;
        var run = history.Replay.RunAsync([MessageSamples.Store(Topic, "1")]);
        await history.CloseCaptureCommand.Execute().FirstAsync();
        await run.WaitAsync(timeout.Token);
        await Assert.That(history.Replay.Status).IsEqualTo("The replay was stopped after 0 of 1 messages.");
        var published = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Session.OnCall = (_, _) => published.Task;
        run = history.Replay.RunAsync([MessageSamples.Store(Topic, "1")]);
        history.Dispose();
        published.SetResult();
        await run.WaitAsync(timeout.Token);
        await Assert.That(history.Replay.IsRunning).IsFalse();
    }

    /// <summary>Checks that a replay ends when the broker is not available.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ReplayEndsAfterManyFailuresAsync()
    {
        await using var host = new ToolkitModelHost();
        host.Session.OnCall = static (_, _) => Task.FromException(new InvalidOperationException("Not connected."));
        var messages = new StoredMessage[CaptureReplayer.MaximumFailures];
        Array.Fill(messages, MessageSamples.Store(Topic, "1"));
        await host.Model.History.Replay.RunAsync(messages);
        await Assert.That(host.Model.History.Replay.Status).IsEqualTo(
            "The replay was stopped after 0 of 10 messages. 10 messages in a row could not be published. Not connected.");
        await Assert.That(host.Model.LogEntries[0].Level).IsEqualTo(ToolkitLogLevel.Error);
        await Assert.That(host.FindLog(ReplaySource)).Count().IsEqualTo(1);
    }

    /// <summary>Lets the client receive a message.</summary>
    /// <param name="host">The view model and its session.</param>
    /// <param name="payload">The payload text.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Receive(ToolkitModelHost host, string payload) => host.Session.Outputs.ReportMessage(MessageSamples.Observe(Topic, payload));

    /// <summary>Writes a capture with many equal messages.</summary>
    /// <param name="path">The file path.</param>
    /// <param name="count">The number of messages.</param>
    /// <returns>The asynchronous write.</returns>
    private static async Task WriteLinesAsync(string path, int count)
    {
        await using var writer = File.CreateText(path);
        for (var index = 0; index < count; index++)
        {
            await writer.WriteAsync("{\"time\":\"2026-01-01T00:00:00Z\",\"topic\":\"a\"}\n");
        }
    }
}
