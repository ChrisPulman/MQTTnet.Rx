// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Rx.Toolkit.Configuration;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies how the workspace lists messages, topics, log entries and dashboard tiles.</summary>
public sealed class WorkspaceMessageTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The source of packet entries.</summary>
    private const string PacketSource = "Packet";

    /// <summary>Checks that a selected topic stays selected while other messages arrive.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task IncomingMessagesKeepTopicSelectionAsync()
    {
        await using var host = new ToolkitModelHost();
        Receive(host, Topic, "1");
        host.Model.History.Refresh();
        host.Model.History.Selected = host.Model.History.Rows[0];
        await Assert.That(host.Model.SelectedTopicNode).IsNull();
        var node = host.Model.Topics[0].Children[0];
        host.Model.SelectedTopicNode = node;
        Receive(host, "other/value", "2");
        await Assert.That(host.Model.SelectedTopicNode).IsSameReferenceAs(node);
        await Assert.That(host.Model.History.Selected).IsNull();
    }

    /// <summary>Checks that the topic tree stops growing at its limit and still counts known topics.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TopicTreeHasLimitAsync()
    {
        const int limit = 2;
        var tree = new TopicTreeViewModel(limit);
        await using var host = new ToolkitModelHost();
        var known = CreateMessage(host, Topic, "1");
        await Assert.That(tree.Record(known)).IsTrue();
        await Assert.That(tree.Record(CreateMessage(host, "plant/other", "1"))).IsFalse();
        await Assert.That(tree.Record(known)).IsTrue();
        tree.Clear();
        await Assert.That(tree.Record(CreateMessage(host, "plant/other", "1"))).IsTrue();
    }

    /// <summary>Checks that a full topic tree is reported once.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FullTopicTreeIsReportedOnceAsync()
    {
        const int levels = 20_001;
        await using var host = new ToolkitModelHost();
        var topic = string.Join('/', Enumerable.Repeat("a", levels));
        Receive(host, topic, "1");
        Receive(host, topic, "2");
        await Assert.That(host.FindLog("Topics")).Count().IsEqualTo(1);
        await host.Model.ClearMessagesCommand.Execute().FirstAsync();
        await Assert.That(host.Model.Topics[0].Children).IsEmpty();
    }

    /// <summary>Checks that a packet trace cannot displace other entries and can be switched off.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PacketTraceKeepsOtherEntriesAsync()
    {
        const int packets = 2_000;
        await using var host = new ToolkitModelHost();
        host.Session.Outputs.Write(ToolkitLogLevel.Error, "Client", "important");
        for (var index = 0; index < packets; index++)
        {
            host.Session.Outputs.Write(ToolkitLogLevel.Trace, PacketSource, "packet");
        }

        await Assert.That(host.Model.LogEntries).Count().IsEqualTo(LogViewModel.MaximumEntries);
        await Assert.That(host.FindLog("Client")).Contains("important");
        await host.Model.ClearMessagesCommand.Execute().FirstAsync();
        var count = host.FindLog(PacketSource).Count;
        host.Model.LogMonitor.SelectedLibraryLevel = host.Model.LogMonitor.LibraryLevels[0];
        new MqttNetLogBridge(host.Session.Outputs, PacketSource).Publish(MqttNetLogLevel.Verbose, "MqttChannelAdapter", "packet", null, null);
        await Assert.That(host.FindLog(PacketSource)).Count().IsEqualTo(count);
    }

    /// <summary>Checks that dropped events are reported with their number.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DroppedEventsAreReportedAsync()
    {
        const int excess = 3;
        var posted = new Queue<Action>();
        await using var context = new ToolkitContext(new FakeToolkitSession(), new ManualTimeProvider(), posted.Enqueue);
        for (var index = 0; index < UiEventQueue.Capacity + excess; index++)
        {
            context.Ui.EnqueueOrDrop(static () => { });
        }

        while (posted.TryDequeue(out var action))
        {
            action();
        }

        await Assert.That(context.Log.Entries).Count().IsEqualTo(1);
        await Assert.That(context.Log.Entries[0].Message).StartsWith("3 observed events were not shown");
    }

    /// <summary>Checks that a wildcard filter cannot become a tile.</summary>
    /// <param name="topic">The entered topic.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("plant/#")]
    [Arguments("plant/+/value")]
    [Arguments(" ")]
    public async Task TileNeedsConcreteTopicAsync(string topic)
    {
        await using var host = new ToolkitModelHost();
        host.Model.Publisher.Topic = topic;
        await host.Model.AddSelectedTopicDashboardTileCommand.Execute().FirstAsync();
        await Assert.That(host.Model.DashboardTiles).IsEmpty();
        await Assert.That(host.FindLog("Dashboard")[0]).StartsWith("Select or enter a concrete topic");
    }

    /// <summary>Checks that a wildcard tile in a saved layout is skipped.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SavedWildcardTileIsSkippedAsync()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.CreateFilePath("layout.json");
        new DashboardLayoutStore(path).Save([CreateLayout("plant/#"), CreateLayout(Topic)]);
        await using var model = new MainWindowViewModel(new FakeToolkitSession(), TimeProvider.System, static action => action(), path);
        await Assert.That(model.DashboardTiles).Count().IsEqualTo(1);
        await Assert.That(model.DashboardTiles[0].Topic).IsEqualTo(Topic);
    }

    /// <summary>Checks that an unreadable layout is kept as a copy and that a save leaves no temporary file.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnreadableLayoutIsKeptAsync()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.CreateFilePath("layout.json");
        const int expectedFiles = 2;
        await File.WriteAllTextAsync(path, "[{\"topic\":");
        await using (var model = new MainWindowViewModel(new FakeToolkitSession(), TimeProvider.System, static action => action(), path))
        {
            await model.SaveDashboardLayoutCommand.Execute().FirstAsync();
        }

        await Assert.That(await File.ReadAllTextAsync(path + DashboardLayoutStore.BackupSuffix)).IsEqualTo("[{\"topic\":");
        await Assert.That(await File.ReadAllTextAsync(path)).IsEqualTo("[]");
        await Assert.That(Directory.GetFiles(directory.Path)).Count().IsEqualTo(expectedFiles);
    }

    /// <summary>Creates a saved tile.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The tile.</returns>
    private static DashboardTileLayout CreateLayout(string topic) =>
        new(topic, DashboardVisualKind.Text, true, string.Empty, 0, 1, false, false, Protocol.MqttQualityOfServiceLevel.AtMostOnce);

    /// <summary>Creates a received message.</summary>
    /// <param name="host">The view model and its session.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload text.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ObservedMessage CreateMessage(ToolkitModelHost host, string topic, string payload) =>
        new(host.Session.Outputs.Snapshot(new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(payload).Build(), "Client received"), MessageOrigin.Client, null, null);

    /// <summary>Lets the session receive a message.</summary>
    /// <param name="host">The view model and its session.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload text.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Receive(ToolkitModelHost host, string topic, string payload) =>
        host.Session.Outputs.ReportMessage(CreateMessage(host, topic, payload));
}
