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
using MQTTnet.Rx.Toolkit.Exchanges;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Rx.Toolkit.Views;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the exchange analysis in the window.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class ExchangesViewTests
{
    /// <summary>Checks that the tables show the exchanges, keep the selection during updates and sort by every column.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ExchangesAreShownAsync()
    {
        const int columns = 10;
        const int statistics = 2;
        const ushort identifier = 5;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        using var sink = RecordingLogSink.Install();
        window.OpenTab("Exchanges");
        await Assert.That(window.FindNamed<TextBlock>("NoExchangesTextBlock").IsVisible).IsTrue();
        var publish = PacketFactory.CreatePublish("plant/value", MqttQualityOfServiceLevel.AtLeastOnce, identifier);
        publish.Dup = true;
        host.Session.Outputs.BrokerPackets.OnNext(new(clock.GetLocalNow(), MqttPacketFlowDirection.Outbound, PacketFactory.ClientId, publish));
        clock.Advance(TimeSpan.FromMilliseconds(1));
        host.Session.Outputs.ClientPackets.OnNext(
            PacketFactory.Encode(clock.GetLocalNow(), MqttPacketFlowDirection.Outbound, MqttProtocolVersion.V500, new MqttPingReqPacket()));
        clock.Advance(ExchangesViewModel.RefreshInterval);
        Dispatcher.UIThread.RunJobs();
        var grid = window.FindNamed<DataGrid>("ExchangesDataGrid");
        await Assert.That(window.FindNamed<TextBlock>("NoExchangesTextBlock").IsVisible).IsFalse();
        await Assert.That(host.Model.Exchanges.Statistics).Count().IsEqualTo(statistics);
        grid.SelectedIndex = 1;
        clock.Advance(ExchangesViewModel.RefreshInterval);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(((ExchangeRow)grid.SelectedItem!).First.Topic).IsEqualTo("plant/value");
        await Assert.That(window.FindNamed<SelectableTextBlock>("ExchangeExplanationTextBlock").Text).StartsWith("The client has not sent PUBACK yet.");
        await Assert.That(window.FindNamed<ItemsControl>("ExchangeStepsItemsControl").ItemCount).IsEqualTo(1);
        await Assert.That(grid.Columns).Count().IsEqualTo(columns);
        foreach (var column in grid.Columns)
        {
            column.Sort(ListSortDirection.Ascending);
            Dispatcher.UIThread.RunJobs();
            var first = GetFirst(grid.CollectionView);
            column.Sort(ListSortDirection.Descending);
            Dispatcher.UIThread.RunJobs();
            await Assert.That(GetFirst(grid.CollectionView)).IsNotSameReferenceAs(first).Because(column.Header?.ToString() ?? string.Empty);
        }

        await Assert.That(sink.Problems).IsEmpty();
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
}
