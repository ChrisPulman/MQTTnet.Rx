// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Packets;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Rx.Toolkit.Views;
using ReactiveUI.Primitives;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the packet monitor in the window.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class PacketsViewTests
{
    /// <summary>The name of the tab.</summary>
    private const string Tab = "Packets";

    /// <summary>The name of the table.</summary>
    private const string Table = "PacketsDataGrid";

    /// <summary>The topic of the selected packet.</summary>
    private const string FirstTopic = "plant/first";

    /// <summary>The topic of a later packet.</summary>
    private const string SecondTopic = "plant/second";

    /// <summary>Checks that new packets, also in large numbers, keep the selected packet and its details.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task NewPacketsKeepSelectionAsync()
    {
        const int burst = FilteredRows<PacketEntry>.ReplaceThreshold + 1;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        window.OpenTab(Tab);
        var grid = window.FindNamed<DataGrid>(Table);
        await Assert.That(window.FindNamed<TextBlock>("NoPacketsTextBlock").IsVisible).IsTrue();
        Receive(host, clock, FirstTopic, 1);
        await Assert.That(window.FindNamed<TextBlock>("NoPacketsTextBlock").IsVisible).IsFalse();
        grid.SelectedIndex = 0;
        Receive(host, clock, SecondTopic, 1);
        await Assert.That(grid.SelectedIndex).IsEqualTo(1);
        Receive(host, clock, SecondTopic, burst);
        await Assert.That(grid.SelectedIndex).IsEqualTo(burst + 1);
        await Assert.That(host.Model.Packets.SelectedPacket!.Topic).IsEqualTo(FirstTopic);
        await Assert.That(window.FindNamed<ItemsControl>("PacketFieldsItemsControl").ItemCount).IsGreaterThan(0);
        window.Close();
    }

    /// <summary>Checks that the details stay readable when the selected packet has left the table.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task HiddenSelectionKeepsDetailsAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Packets;
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        window.OpenTab(Tab);
        var grid = window.FindNamed<DataGrid>(Table);
        Receive(host, clock, FirstTopic, 1);
        Receive(host, clock, SecondTopic, 1);
        grid.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        model.SearchText = SecondTopic;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(grid.SelectedItem).IsNull();
        await Assert.That(HasTopic(model.Fields, FirstTopic)).IsTrue();
        model.SearchText = string.Empty;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(((PacketEntry)grid.SelectedItem!).Topic).IsEqualTo(FirstTopic);
        Receive(host, clock, SecondTopic, PacketMonitorViewModel.Capacity);
        await Assert.That(grid.SelectedItem).IsNull();
        await Assert.That(HasTopic(model.Fields, FirstTopic)).IsTrue();
        await model.ClearCommand.Execute().FirstAsync();
        Dispatcher.UIThread.RunJobs();
        await Assert.That(model.Fields).IsEmpty();
        window.Close();
    }

    /// <summary>Checks that every column header sorts the table in both directions.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EveryColumnSortsPacketsAsync()
    {
        const int columns = 12;
        const int identifier = 7;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        window.OpenTab(Tab);
        var publish = PacketFactory.CreatePublish(FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce, identifier);
        publish.Dup = true;
        publish.Retain = true;
        host.Session.Outputs.BrokerPackets.OnNext(new(clock.GetLocalNow(), MqttPacketFlowDirection.Inbound, PacketFactory.ClientId, publish));
        host.Session.Outputs.ClientPackets.OnNext(
            PacketFactory.Encode(clock.GetLocalNow(), MqttPacketFlowDirection.Outbound, MqttProtocolVersion.V500, new MqttDisconnectPacket()));
        clock.Advance(RefreshTimer.Interval);
        Dispatcher.UIThread.RunJobs();
        var grid = window.FindNamed<DataGrid>(Table);
        await Assert.That(grid.Columns).Count().IsEqualTo(columns);
        foreach (var column in grid.Columns)
        {
            var name = column.Header?.ToString() ?? string.Empty;
            column.Sort(ListSortDirection.Ascending);
            Dispatcher.UIThread.RunJobs();
            var first = GetFirst(grid.CollectionView);
            column.Sort(ListSortDirection.Descending);
            Dispatcher.UIThread.RunJobs();
            await Assert.That(GetFirst(grid.CollectionView)).IsNotSameReferenceAs(first).Because(name);
        }

        window.Close();
    }

    /// <summary>Gets the first row in display order.</summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The row.</returns>
    private static object? GetFirst(IEnumerable rows)
    {
        var enumerator = rows.GetEnumerator();
        return enumerator.MoveNext() ? enumerator.Current : null;
    }

    /// <summary>Determines whether the details show a topic.</summary>
    /// <param name="fields">The details.</param>
    /// <param name="topic">The topic.</param>
    /// <returns><see langword="true"/> when the topic is shown.</returns>
    private static bool HasTopic(IReadOnlyList<PacketField> fields, string topic)
    {
        foreach (var field in fields)
        {
            if (field == new PacketField("Topic", topic))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lets the broker receive messages and runs the delayed update.</summary>
    /// <param name="host">The tested window model.</param>
    /// <param name="clock">The clock of the model.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="count">The number of messages.</param>
    private static void Receive(ToolkitModelHost host, ManualTimeProvider clock, string topic, int count)
    {
        for (var index = 0; index < count; index++)
        {
            host.Session.Outputs.BrokerPackets.OnNext(new(
                clock.GetLocalNow(),
                MqttPacketFlowDirection.Inbound,
                PacketFactory.ClientId,
                PacketFactory.CreatePublish(topic, MqttQualityOfServiceLevel.AtMostOnce, 0)));
        }

        clock.Advance(RefreshTimer.Interval);
        Dispatcher.UIThread.RunJobs();
    }
}
