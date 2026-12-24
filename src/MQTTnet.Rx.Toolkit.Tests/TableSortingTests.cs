// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.ComponentModel;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Configuration;
using MQTTnet.Rx.Toolkit.Discovery;
using MQTTnet.Rx.Toolkit.MessageChecks;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Statistics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Rx.Toolkit.Views;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the tables of the workspace and the place of the saved layout.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class TableSortingTests
{
    /// <summary>The first text in alphabetical order.</summary>
    private const string Low = "a";

    /// <summary>The last text in alphabetical order.</summary>
    private const string High = "b";

    /// <summary>The first topic in alphabetical order. It has an empty level.</summary>
    private const string LowTopic = "a//a";

    /// <summary>The last topic in alphabetical order.</summary>
    private const string HighTopic = "zb";

    /// <summary>Checks that every column header sorts its table in both directions.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EveryColumnSortsItsTableAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model;
        model.LogEntries.Clear();
        model.LogEntries.Add(new(DateTimeOffset.UnixEpoch.AddDays(1), ToolkitLogLevel.Error, High, High));
        model.LogEntries.Add(new(DateTimeOffset.UnixEpoch, ToolkitLogLevel.Trace, Low, Low));
        ReceiveTraffic(host.Session, clock);
        model.Discovery.Brokers.Add(new(High, 1 + 1, ProbeTransport.Tls, High, High, High));
        model.Discovery.Brokers.Add(new(Low, 1, ProbeTransport.Tcp, Low, Low, Low));
        AddDevices(model, clock);
        model.EmbeddedBroker.Monitor.Show(BrokerSamples.CreateSnapshot());
        model.SystemTopics.Metrics.Show(BrokerSamples.CreateMetrics(), 1 + 1, string.Empty);
        var window = new MainWindow { ViewModel = model };
        window.Show();
        window.ExpandAll();
        var tabs = window.FindAll<TabControl>()[0];
        HashSet<string> sorted = [];
        foreach (var grid in tabs.FindAll<DataGrid>())
        {
            grid.Reveal();

            // The tables of other areas have sorting tests of their own.
            if (grid.ItemsSource is not IList { Count: > 1 })
            {
                continue;
            }

            foreach (var column in grid.Columns)
            {
                var name = $"{grid.Name}.{column.Header}";
                column.Sort(ListSortDirection.Descending);
                Dispatcher.UIThread.RunJobs();
                await Assert.That(IsLowestRowFirst(grid)).IsFalse().Because(name);
                column.Sort(ListSortDirection.Ascending);
                Dispatcher.UIThread.RunJobs();
                await Assert.That(IsLowestRowFirst(grid)).IsTrue().Because(name);
                _ = sorted.Add(name);
            }
        }

        const int columns = 88;
        await Assert.That(sorted).Count().IsEqualTo(columns);
        window.Close();
    }

    /// <summary>Checks that the layout has an absolute path when the data folder does not exist yet.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LayoutPathIsAbsoluteWithoutDataFolderAsync()
    {
        const string variable = "XDG_DATA_HOME";
        using var directory = new TemporaryDirectory();
        var previous = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, directory.CreateFilePath("missing"));
        try
        {
            await Assert.That(Path.IsPathFullyQualified(DashboardLayoutStore.DefaultPath)).IsTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    /// <summary>Adds two devices with several values and two retained messages. The second row comes first in every ascending order.</summary>
    /// <param name="model">The view model.</param>
    /// <param name="clock">The clock of the view model.</param>
    private static void AddDevices(MainWindowViewModel model, ManualTimeProvider clock)
    {
        const string homie = """{"name":"b","type":"b","nodes":{"n":{"properties":{"b":{"datatype":"b","unit":"b"},"a":{"datatype":"a","unit":"a"},"c":{"datatype":"c","unit":"c"}}}}}""";
        const string homeAssistant = """{"dev":{"name":"a"},"cmps":{"b":{"p":"b","unit_of_meas":"b","stat_t":"b"},"a":{"p":"a","unit_of_meas":"a","stat_t":"a"}}}""";
        (string Topic, string Payload)[] messages =
        [
            ("homie/5/d/$description", homie),
            ("homie/5/d/$state", "alert"),
            ("homie/5/d/n/b", High),
            ("homie/5/d/n/a", Low),
            ("homie/5/d/n/c", High),
            ("homeassistant/device/d/config", homeAssistant),
            (High, High),
            (Low, Low),
        ];
        var time = DateTimeOffset.UnixEpoch.AddDays(1);
        foreach (var (topic, payload) in messages)
        {
            time = time.AddSeconds(-1);
            model.Devices.Observe(new(topic, Encoding.UTF8.GetBytes(payload), true, time));
        }

        clock.Advance(DevicesViewModel.UpdateInterval);
        model.RetainedMessages.Messages =
        [
            new(High, 1, High),
            new(Low, 0, Low),
        ];
    }

    /// <summary>Determines whether the first visible row has the lowest value in every column.</summary>
    /// <param name="grid">The table. Unless it shows traffic, its second row is the lowest one.</param>
    /// <returns><see langword="true"/> when the lowest row is the first one.</returns>
    private static bool IsLowestRowFirst(DataGrid grid)
    {
        var rows = ((IEnumerable)grid.CollectionView).GetEnumerator();
        _ = rows.MoveNext();
        return rows.Current switch
        {
            StoredMessage message => message.Message.Topic == LowTopic,
            LiveRow<IssueGroup> issue => issue.Data.Topic == LowTopic,
            LiveRow<TopicTraffic> traffic => traffic.Data.Topic == LowTopic,
            var row => ReferenceEquals(row, ((IList)grid.ItemsSource!)[1]),
        };
    }

    /// <summary>
    /// Lets the session receive one small message on the lowest topic, and larger ones on two topics that differ only in letter case. The
    /// other topics are silent at the end.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="clock">The clock of the statistics.</param>
    private static void ReceiveTraffic(FakeToolkitSession session, ManualTimeProvider clock)
    {
        const int messages = 5;
        var second = TimeSpan.FromSeconds(1);
        var time = MessageSamples.Time.AddDays(1);
        for (var count = 0; count < messages; count++)
        {
            session.Outputs.ReportMessage(MessageSamples.FromClient(MessageSamples.Create(HighTopic, High + High) with { Timestamp = time }));
            session.Outputs.ReportMessage(MessageSamples.FromClient(MessageSamples.Create("zB", High + High) with { Timestamp = time }));
            clock.Advance(second);
        }

        session.Outputs.ReportMessage(MessageSamples.FromBroker(MessageSamples.Create(HighTopic, High + High) with
        {
            Timestamp = time,
            Retain = true,
            QualityOfService = MqttQualityOfServiceLevel.AtLeastOnce,
        }));
        clock.Advance(second * messages);
        session.Outputs.ReportMessage(MessageSamples.Observe(LowTopic, Low));
        clock.Advance(second);
    }
}
