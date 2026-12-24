// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.ComponentModel;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Configuration;
using MQTTnet.Rx.Toolkit.Discovery;
using MQTTnet.Rx.Toolkit.Models;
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

    /// <summary>Checks that every column header sorts its table in both directions.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EveryColumnSortsItsTableAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model;
        var later = DateTimeOffset.UnixEpoch.AddDays(1);
        model.LogEntries.Clear();
        model.LogEntries.Add(new(later, ToolkitLogLevel.Error, High, High));
        model.LogEntries.Add(new(DateTimeOffset.UnixEpoch, ToolkitLogLevel.Trace, Low, Low));
        model.TopicIssues.Add(new(later, High, TopicIssueKind.LeadingSlash, High));
        model.TopicIssues.Add(new(DateTimeOffset.UnixEpoch, Low, TopicIssueKind.EmptyTopic, Low));
        var message = host.Session.Outputs.Snapshot(new MqttApplicationMessageBuilder().WithTopic(High).WithPayload(High).Build(), High);
        model.Messages.Add(message with { Timestamp = later });
        model.Messages.Add(message with { Timestamp = DateTimeOffset.UnixEpoch, Topic = Low, Payload = Low, Source = Low });
        model.Discovery.Brokers.Add(new(High, 1 + 1, ProbeTransport.Tls, High, High, High));
        model.Discovery.Brokers.Add(new(Low, 1, ProbeTransport.Tcp, Low, Low, Low));
        AddDevices(model, clock);
        var window = new MainWindow { ViewModel = model };
        window.Show();
        window.ExpandAll();
        var tabs = window.FindAll<TabControl>()[0];
        HashSet<string> sorted = [];
        foreach (var grid in tabs.FindAll<DataGrid>())
        {
            for (var index = 0; index < tabs.ItemCount && !grid.IsAttachedToVisualTree(); index++)
            {
                tabs.SelectedIndex = index;
                Dispatcher.UIThread.RunJobs();
            }

            foreach (var column in grid.Columns)
            {
                column.Sort(ListSortDirection.Ascending);
                Dispatcher.UIThread.RunJobs();
                var first = GetFirst(grid.CollectionView);
                column.Sort(ListSortDirection.Descending);
                Dispatcher.UIThread.RunJobs();
                var name = $"{grid.Name}.{column.Header}";
                await Assert.That(GetFirst(grid.CollectionView)).IsNotSameReferenceAs(first).Because(name);
                await Assert.That(((IList)grid.ItemsSource!)[1]).IsSameReferenceAs(first).Because(name);
                _ = sorted.Add(name);
            }
        }

        const int columns = 34;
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
            new(High, 1, MqttQualityOfServiceLevel.AtLeastOnce, High),
            new(Low, 0, MqttQualityOfServiceLevel.AtMostOnce, Low),
        ];
    }

    /// <summary>Gets the first row in display order.</summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The row.</returns>
    private static object? GetFirst(IEnumerable rows)
    {
        var enumerator = rows.GetEnumerator();
        return enumerator.MoveNext() ? enumerator.Current : null;
    }
}
