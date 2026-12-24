// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Rx.Toolkit.Views;
using ReactiveUI.Primitives;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the filter, the details and the export of the log.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class LogMonitorTests
{
    /// <summary>The source of the entries written by the client.</summary>
    private const string ClientSource = "Client";

    /// <summary>The source of the entries written by the broker.</summary>
    private const string BrokerSource = "Broker";

    /// <summary>The message about a connection.</summary>
    private const string Connected = "connected";

    /// <summary>The message about a refused connection.</summary>
    private const string Refused = "refused";

    /// <summary>The text of the exception.</summary>
    private const string Failure = "no route";

    /// <summary>Checks that the level and the text select entries, also while new entries arrive.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FilterSelectsEntriesAsync()
    {
        const int warnings = 2;
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var model = host.Model.LogMonitor;
        await model.ClearCommand.Execute().FirstAsync();
        WriteEntries(host);
        await Assert.That(GetMessages(model)).IsEqualTo("refused, slow, started, packet");
        await Assert.That(model.Summary).IsEqualTo("4 of 4 entries shown.");
        model.SelectedLevel = model.Levels[warnings];
        await Assert.That(GetMessages(model)).IsEqualTo("refused, slow");
        host.Session.Outputs.Write(ToolkitLogLevel.Info, ClientSource, Connected);
        host.Session.Outputs.Write(ToolkitLogLevel.Warning, ClientSource, "lost");
        await Assert.That(GetMessages(model)).IsEqualTo("lost, refused, slow");
        await Assert.That(model.Summary).IsEqualTo("3 of 6 entries shown.");
        model.SelectedLevel = null;
        model.SearchText = " BROKER ";
        await Assert.That(GetMessages(model)).IsEqualTo("slow, started");
        model.SearchText = Failure;
        await Assert.That(GetMessages(model)).IsEqualTo(Refused);
        model.SearchText = "PACK";
        await Assert.That(GetMessages(model)).IsEqualTo("packet");
    }

    /// <summary>Checks that the level of MQTTnet messages is applied to the session.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LibraryLevelIsAppliedAsync()
    {
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var model = host.Model.LogMonitor;
        await Assert.That(model.SelectedLibraryLevel!.Value).IsEqualTo(host.Session.LibraryLogLevel);
        foreach (var level in model.LibraryLevels)
        {
            model.SelectedLibraryLevel = level;
            await Assert.That(host.Session.LibraryLogLevel).IsEqualTo(level.Value);
        }

        model.SelectedLibraryLevel = null;
        await Assert.That(host.Session.LibraryLogLevel).IsEqualTo(LibraryLogLevel.Warning);
    }

    /// <summary>Checks that a full log reports removed entries and keeps the text of the selected one.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FullLogReportsRemovedEntriesAsync()
    {
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var model = host.Model.LogMonitor;
        await model.ClearCommand.Execute().FirstAsync();
        host.Session.Outputs.Write(ToolkitLogLevel.Error, ClientSource, Refused, new InvalidOperationException(Failure));
        model.SelectedEntry = model.VisibleEntries[0];
        var details = model.Details;
        await Assert.That(details).Contains($"Error  Client{Environment.NewLine}{Refused}{Environment.NewLine}{Environment.NewLine}System.InvalidOperationException: {Failure}");
        for (var index = 1; index < LogViewModel.MaximumEntries; index++)
        {
            host.Session.Outputs.Write(ToolkitLogLevel.Info, ClientSource, Connected);
        }

        await Assert.That(model.Summary).IsEqualTo("800 of 800 entries shown.");
        await Assert.That(model.SelectedEntry).IsNotNull();
        host.Session.Outputs.Write(ToolkitLogLevel.Info, ClientSource, Connected);
        await Assert.That(model.Summary).IsEqualTo("800 of 800 entries shown. 1 older entries were removed.");
        await Assert.That(model.SelectedEntry).IsNull();
        await Assert.That(model.Details).IsEqualTo(details);
        await model.ClearCommand.Execute().FirstAsync();
        await Assert.That(model.Summary).IsEqualTo("0 of 0 entries shown.");
        await Assert.That(model.Details).IsEmpty();
    }

    /// <summary>Checks that the shown entries are exported in the order of their time.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ShownEntriesAreExportedAsync()
    {
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var model = host.Model.LogMonitor;
        await model.ClearCommand.Execute().FirstAsync();
        WriteEntries(host);
        model.SearchText = BrokerSource;
        using var storage = new FakeStorage();
        await model.ExportCommand.Execute(storage.Provider).FirstAsync();
        var lines = storage.Text.TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        await Assert.That(lines[0]).IsEqualTo("Time,Level,Source,Message,Details");
        await Assert.That(lines[1]).EndsWith(",Info,Broker,started,");
        await Assert.That(lines[^1]).EndsWith(",Warning,Broker,slow,");
        await Assert.That(host.FindLog("Export")[0]).IsEqualTo($"Exported log to {FakeStorage.FileName}.");
    }

    /// <summary>Checks that the window filters the table, keeps the selection and shows the complete entry.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LogIsShownAsync()
    {
        const int entries = 4;
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        using var sink = RecordingLogSink.Install();
        window.OpenTab("Log");
        await host.Model.LogMonitor.ClearCommand.Execute().FirstAsync();
        Dispatcher.UIThread.RunJobs();
        await Assert.That(window.FindNamed<TextBlock>("NoLogEntriesTextBlock").IsVisible).IsTrue();
        WriteEntries(host);
        Dispatcher.UIThread.RunJobs();
        var grid = window.FindNamed<DataGrid>("LogEntriesDataGrid");
        await Assert.That(window.FindNamed<TextBlock>("NoLogEntriesTextBlock").IsVisible).IsFalse();
        await Assert.That(host.Model.LogMonitor.VisibleEntries).Count().IsEqualTo(entries);
        grid.SelectedIndex = 0;
        host.Session.Outputs.Write(ToolkitLogLevel.Info, ClientSource, Connected);
        grid.Columns[1].Sort(ListSortDirection.Descending);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(((MqttLogEntry)grid.SelectedItem!).Message).IsEqualTo(Refused);
        await Assert.That(window.FindNamed<TextBox>("LogDetailsTextBox").Text).Contains(Failure);
        window.FindNamed<ComboBox>("LogLevelComboBox").SelectedIndex = host.Model.LogMonitor.Levels.Count - 1;
        window.FindNamed<ComboBox>("LibraryLogLevelComboBox").SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(host.Model.LogMonitor.VisibleEntries).Count().IsEqualTo(1);
        await Assert.That(host.Session.LibraryLogLevel).IsEqualTo(LibraryLogLevel.Off);
        await Assert.That(window.FindNamed<TextBlock>("LogSummaryTextBlock").Text).IsEqualTo("1 of 5 entries shown.");
        await Assert.That(sink.Problems).IsEmpty();
        window.Close();
    }

    /// <summary>Joins the messages of the shown entries.</summary>
    /// <param name="model">The view model.</param>
    /// <returns>The messages, starting with the newest.</returns>
    private static string GetMessages(LogMonitorViewModel model)
    {
        List<string> messages = [];
        foreach (var entry in model.VisibleEntries)
        {
            messages.Add(entry.Message);
        }

        return string.Join(", ", messages);
    }

    /// <summary>Writes one entry of each level.</summary>
    /// <param name="host">The tested model.</param>
    private static void WriteEntries(ToolkitModelHost host)
    {
        host.Session.Outputs.Write(ToolkitLogLevel.Trace, ClientSource, "packet");
        host.Session.Outputs.Write(ToolkitLogLevel.Info, BrokerSource, "started");
        host.Session.Outputs.Write(ToolkitLogLevel.Warning, BrokerSource, "slow");
        host.Session.Outputs.Write(ToolkitLogLevel.Error, ClientSource, Refused, new InvalidOperationException(Failure));
    }
}
