// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.ComponentModel;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Statistics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Rx.Toolkit.Views;
using NSubstitute;
using ReactiveUI.Primitives;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the message, statistics and issue areas in a window.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class MonitoringViewTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The name of the chosen file.</summary>
    private const string FileName = "traffic.jsonl";

    /// <summary>The name of the table in the Messages tab.</summary>
    private const string HistoryTable = "HistoryDataGrid";

    /// <summary>The distance of the pointer from the corner of a row.</summary>
    private const double RowOffset = 10;

    /// <summary>Limits the wait for a timer.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Checks that an opened tab shows the current state and that its editors work.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OpenedTabsShowTrafficAsync()
    {
        await using var host = new ToolkitModelHost();
        var model = host.Model;
        var window = new MainWindow { ViewModel = model };
        window.Show();
        host.Session.Outputs.ReportMessage(MessageSamples.Observe(Topic, "{"));
        await Assert.That(model.History.Rows).IsEmpty();
        await model.ShowMessagesCommand.Execute(Topic).FirstAsync();
        Dispatcher.UIThread.RunJobs();
        await Assert.That(model.History.Rows).Count().IsEqualTo(1);
        await Assert.That(window.FindNamed<DataGrid>(HistoryTable).IsEffectivelyVisible).IsTrue();
        await Assert.That(window.FindNamed<TextBox>("HistoryTopicTextBox").Text).IsEqualTo("plant/value/#");
        window.FindNamed<TextBox>("HistoryTopicTextBox").Text = "other";
        await Assert.That(model.History.Rows).IsEmpty();
        await model.History.ExportCsvCommand.Execute().FirstAsync();
        await model.History.OpenCaptureCommand.Execute().FirstAsync();
        await Assert.That(model.History.IsCaptureOpen).IsFalse();
        var tabs = window.FindAll<TabControl>()[0];
        for (var index = 0; index < tabs.ItemCount; index++)
        {
            tabs.SelectedIndex = index;
            Dispatcher.UIThread.RunJobs();
        }

        await Assert.That(model.IsMessagesTabOpen).IsFalse();
        await Assert.That(model.Statistics.Rows).Count().IsEqualTo(1);
        await Assert.That(model.Issues.Rows).Count().IsEqualTo(1);
        window.Close();
    }

    /// <summary>Checks that both message tables share a selection, and that no other message is selected when the selected one is removed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RemovedMessageLeavesNoSelectionAsync()
    {
        const int capacity = 100;
        await using var host = new ToolkitModelHost();
        var history = host.Model.History;
        history.Capacity = capacity;
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        ReceiveMany(host, capacity);
        history.Refresh();
        Dispatcher.UIThread.RunJobs();
        var tabs = window.FindAll<TabControl>()[0];
        host.Model.IsMessagesTabOpen = true;
        ClickFirstRow(window.FindNamed<DataGrid>(HistoryTable), window);
        var selected = await Assert.That(history.Selected).IsNotNull();
        tabs.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(window.FindNamed<DataGrid>("MessagesDataGrid").SelectedItem).IsSameReferenceAs(selected);
        host.Model.IsMessagesTabOpen = true;
        history.IsPaused = true;
        ReceiveMany(host, capacity);
        history.IsPaused = false;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(history.Selected).IsNull();
        await Assert.That(history.Details.Summary).IsEqualTo(MessageHistory.MessageProperties.Summarize(selected));
        ReceiveMany(host, capacity);
        history.Refresh();
        Dispatcher.UIThread.RunJobs();
        await Assert.That(history.Selected).IsNull();
        window.Close();
    }

    /// <summary>Checks that a table stays sorted by the chosen column when its values change.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ChangedValuesKeepChosenOrderAsync()
    {
        const string busyTopic = "plant/busy";
        await using var host = new ToolkitModelHost();
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        ReceiveMany(host, 1 + 1);
        host.Session.Outputs.ReportMessage(MessageSamples.Observe(busyTopic, "1"));
        var table = window.FindNamed<DataGrid>("TopicTrafficDataGrid");
        table.Reveal();
        foreach (var column in table.Columns)
        {
            if (column.Header is "Count")
            {
                column.Sort(ListSortDirection.Descending);
            }
        }

        await Assert.That(GetFirstTopic()).IsEqualTo(Topic);
        window.FindAll<TabControl>()[0].SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        host.Session.Outputs.ReportMessage(MessageSamples.Observe(busyTopic, "2"));
        host.Session.Outputs.ReportMessage(MessageSamples.Observe(busyTopic, "3"));
        table.Reveal();
        await Assert.That(GetFirstTopic()).IsEqualTo(busyTopic);
        window.Close();

        string? GetFirstTopic()
        {
            var rows = ((IEnumerable)table.CollectionView).GetEnumerator();
            return rows.MoveNext() ? ((LiveRow<TopicTraffic>)rows.Current!).Data.Topic : null;
        }
    }

    /// <summary>Checks that a message table without a view model selects nothing.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TableWithoutHistoryIsAcceptedAsync()
    {
        var table = new DataGrid { ItemsSource = new List<string> { Topic } };
        table.ShareSelectionWhileVisible();
        var window = new Window { Content = table };
        window.Show();
        table.SelectedIndex = 0;
        await Assert.That(table.SelectedItem).IsEqualTo(Topic);
        window.Content = null;
        window.Close();
    }

    /// <summary>Checks that a view is updated repeatedly while it is visible, but not without a view model.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task VisibleViewIsUpdatedAsync()
    {
        var updates = 0;
        var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var view = new Border();
        view.RefreshWhileVisible<string>(TimeSpan.FromMilliseconds(1), topic =>
        {
            updates++;
            if (topic == Topic && updates > 1)
            {
                _ = updated.TrySetResult();
            }
        });
        var window = new Window { Content = view };
        window.Show();
        await Assert.That(updates).IsEqualTo(0);
        view.DataContext = Topic;
        await updated.Task.WaitAsync(Limit);
        window.Content = null;
        var last = updates;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(updates).IsEqualTo(last);
        window.Close();
    }

    /// <summary>Checks the texts of a chart and the value below the pointer.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ChartShowsValueBelowPointerAsync()
    {
        const double width = 400;
        const double height = 100;
        const double largest = 30;
        var chart = new RateChart();
        var window = new Window { Content = chart, Width = width, Height = height };
        window.Show();
        await Assert.That(ReadTexts(chart)).IsEqualTo("1 messages/s;");
        chart.Values = [0, 1, largest];
        await Assert.That(ReadTexts(chart)).IsEqualTo("50 messages/s;3 s ago;now;");
        window.MouseMove(new(width - 1, height / (1 + 1)));
        await Assert.That(ReadTexts(chart)).IsEqualTo("50 messages/s;3 s ago;now;30 messages/s, 1 s ago;");
        chart.IsBytes = true;
        await Assert.That(ReadTexts(chart)).IsEqualTo("50 B/s;3 s ago;now;30 B/s, 1 s ago;");
        window.MouseMove(new(width * (1 + 1), height));
        await Assert.That(ReadTexts(chart)).IsEqualTo("50 B/s;3 s ago;now;");
        window.Close();
    }

    /// <summary>Checks that the file dialogs suggest a type and a name and open the chosen file.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FileDialogsReturnChosenFileAsync()
    {
        var provider = Substitute.For<IStorageProvider>();
        var file = Substitute.For<IStorageFile>();
        var stream = Stream.Null;
        _ = file.Name.Returns(FileName);
        _ = file.OpenReadAsync().Returns(Task.FromResult(stream));
        _ = file.OpenWriteAsync().Returns(Task.FromResult(stream));
        FilePickerSaveOptions? saveOptions = null;
        _ = provider.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>()).Returns([], [file]);
        _ = provider.SaveFilePickerAsync(Arg.Do<FilePickerSaveOptions>(options => saveOptions = options)).Returns(null, file);
        var picker = new StorageFilePicker(() => provider);
        var type = new Monitoring.PickedFileType("JSON Lines capture", "jsonl");
        await Assert.That(await picker.PickToOpenAsync("Open", type)).IsNull();
        var opened = await Assert.That(await picker.PickToOpenAsync("Open", type)).IsNotNull();
        await Assert.That(opened.Name).IsEqualTo(FileName);
        await Assert.That(await opened.OpenAsync()).IsSameReferenceAs(stream);
        await Assert.That(await picker.PickToSaveAsync("Save", "traffic", type)).IsNull();
        var saved = await Assert.That(await picker.PickToSaveAsync("Save", "traffic", type)).IsNotNull();
        await Assert.That(await saved.OpenAsync()).IsSameReferenceAs(stream);
        await Assert.That(saveOptions!.SuggestedFileName).IsEqualTo(FileName);
        await Assert.That(saveOptions.FileTypeChoices![0].Patterns).IsEquivalentTo(["*.jsonl"]);
    }

    /// <summary>Clicks the first visible row of a table.</summary>
    /// <param name="table">The table.</param>
    /// <param name="window">The window of the table.</param>
    /// <exception cref="InvalidOperationException">The table has no visible row.</exception>
    private static void ClickFirstRow(DataGrid table, Window window)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        foreach (var element in table.GetVisualDescendants())
        {
            if (element is not DataGridRow { IsVisible: true } row || row.TranslatePoint(new(RowOffset, RowOffset), window) is not { } position)
            {
                continue;
            }

            window.MouseDown(position, MouseButton.Left);
            window.MouseUp(position, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            return;
        }

        throw new InvalidOperationException("The table has no visible row.");
    }

    /// <summary>Lets the client receive several messages.</summary>
    /// <param name="host">The view model and its session.</param>
    /// <param name="count">The number of messages.</param>
    private static void ReceiveMany(ToolkitModelHost host, int count)
    {
        for (var number = 0; number < count; number++)
        {
            host.Session.Outputs.ReportMessage(MessageSamples.Observe(Topic, $"{number}"));
        }
    }

    /// <summary>Draws a chart and collects its texts.</summary>
    /// <param name="chart">The chart.</param>
    /// <returns>The texts in the order of drawing, each followed by a semicolon.</returns>
    private static string ReadTexts(RateChart chart)
    {
        Dispatcher.UIThread.RunJobs();
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            chart.Render(context);
        }

        var texts = new StringBuilder();
        AddTexts(drawing, texts);
        return texts.ToString();
    }

    /// <summary>Collects the texts of a drawing.</summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="texts">Receives the texts.</param>
    private static void AddTexts(Drawing drawing, StringBuilder texts)
    {
        if (drawing is GlyphRunDrawing { GlyphRun: { } run })
        {
            _ = texts.Append(run.Characters.Span).Append(';');
        }

        if (drawing is DrawingGroup group)
        {
            foreach (var child in group.Children)
            {
                AddTexts(child, texts);
            }
        }
    }
}
