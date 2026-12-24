// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Rx.Toolkit.Views;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the tabs of the embedded broker and of the broker metrics.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class BrokerViewTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The name of the table of the clients.</summary>
    private const string ClientsGrid = "BrokerClientsDataGrid";

    /// <summary>The titles of the broker tabs with two entries in every table.</summary>
    private static readonly string[] FilledHeaders = ["Settings", "Clients (2)", "Sessions (2)", "Subscriptions (2)", "Retained (2)", "Problems (2)"];

    /// <summary>Checks that every part of both tabs renders with working bindings, with and without data.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EveryTabRendersWithoutBindingErrorsAsync()
    {
        using var sink = RecordingLogSink.Install();
        await using var host = new ToolkitModelHost();
        var model = host.Model;
        var tabs = new TabControl { Items = { new TabItem { Content = new EmbeddedBrokerView() }, new TabItem { Content = new SystemTopicsView() } } };
        var window = new Window { DataContext = model, Content = tabs };
        window.Show();
        RevealAll(window);
        model.EmbeddedBroker.Settings.AllowNetworkAccess = true;
        model.EmbeddedBroker.Settings.UseTls = true;
        model.EmbeddedBroker.Settings.PublishSystemTopics = true;
        model.EmbeddedBroker.Failure = "failure";
        model.EmbeddedBroker.Monitor.IsRunning = true;
        model.EmbeddedBroker.Monitor.Show(BrokerSamples.CreateSnapshot());
        model.EmbeddedBroker.Monitor.RetainedMessages.Selected = model.EmbeddedBroker.Monitor.RetainedMessages.Rows[0];
        model.EmbeddedBroker.Monitor.Problems.Selected = model.EmbeddedBroker.Monitor.Problems.Rows[0];
        model.SystemTopics.Metrics.Show(BrokerSamples.CreateMetrics(), 1 + 1, "note");
        RevealAll(window);
        await Assert.That(sink.Problems).IsEmpty();
        await Assert.That(FindTabHeaders(window)).IsEquivalentTo(
            FilledHeaders,
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(window.FindNamed<TextBlock>("BrokerWarningTextBlock").Text).StartsWith("Warning: Every device");
        await Assert.That(window.FindNamed<TextBlock>("BrokerFailureTextBlock").IsVisible).IsTrue();
        await Assert.That(window.FindNamed<SelectableTextBlock>("RetainedPayloadTextBlock").Text).IsEqualTo(BrokerSamples.High);
        await Assert.That(window.FindNamed<SelectableTextBlock>("ProblemDetailTextBlock").Text).IsEqualTo(BrokerSamples.High);
        window.Close();
    }

    /// <summary>Checks that the editors write into the settings and that passwords are hidden.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EditorsWriteIntoSettingsAsync()
    {
        const int port = 2883;
        const int limit = 50;
        await using var host = new ToolkitModelHost();
        var settings = host.Model.EmbeddedBroker.Settings;
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        RevealAll(window);
        window.FindNamed<NumericUpDown>("BrokerPortEditor").Value = port;
        window.FindNamed<NumericUpDown>("BrokerReceiveMaximumEditor").Value = limit;
        window.FindNamed<CheckBox>("BrokerAllowNetworkCheckBox").IsChecked = true;
        window.FindNamed<TextBox>("BrokerPasswordTextBox").Text = "secret";
        window.FindNamed<TextBox>("BrokerCertificatePasswordTextBox").Text = "other";
        Dispatcher.UIThread.RunJobs();
        await Assert.That(host.Model.Connection.EmbeddedServerPort).IsEqualTo(port);
        await Assert.That((settings.ReceiveMaximum, settings.AllowNetworkAccess, settings.Password, settings.CertificatePassword)).IsEqualTo((limit, true, "secret", "other"));
        await Assert.That(window.FindNamed<TextBox>("BrokerPasswordTextBox").PasswordChar).IsEqualTo('*');
        await Assert.That(window.FindNamed<TextBox>("BrokerCertificatePasswordTextBox").PasswordChar).IsEqualTo('*');
        window.FindNamed<NumericUpDown>("BrokerReceiveMaximumEditor").Value = null;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(settings.ReceiveMaximum).IsNull();
        window.Close();
    }

    /// <summary>Checks the buttons of the window with a running broker and a connected client.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ButtonsControlRunningBrokerAsync(CancellationToken cancellationToken)
    {
        using var directory = new TemporaryDirectory();
        await using var scenario = await BrokerScenario.StartAsync(new() { PersistentSessions = true }, TimeProvider.System, cancellationToken);
        var client = await scenario.ConnectAsync("plc", static builder => builder.WithSessionExpiryInterval(uint.MaxValue), cancellationToken);
        _ = await client.PublishAsync(new MqttApplicationMessageBuilder().WithTopic("a").WithPayload("1").WithRetainFlag().Build(), cancellationToken);
        await using var model = new MainWindowViewModel(
            scenario.Session,
            TimeProvider.System,
            static action => Dispatcher.UIThread.Post(action),
            directory.CreateFilePath("layout.json"));
        var monitor = model.EmbeddedBroker.Monitor;
        var window = new MainWindow { ViewModel = model };
        window.Show();
        RevealAll(window);
        await WaitAsync(() => monitor.RetainedMessages.Count == 1);
        await Assert.That(window.FindNamed<Button>("BrokerStartButton").IsVisible).IsFalse();
        await Assert.That(window.FindNamed<Button>("BrokerApplyButton").IsVisible).IsTrue();

        var disconnect = window.FindNamed<Button>("DisconnectClientButton");
        await Assert.That(disconnect.IsEnabled).IsFalse();
        window.FindNamed<DataGrid>(ClientsGrid).Reveal();
        window.FindNamed<DataGrid>(ClientsGrid).SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(disconnect.IsEnabled).IsTrue();
        disconnect.Command!.Execute(null);
        await WaitAsync(() => monitor.Clients.Count == 0);

        window.FindNamed<DataGrid>("BrokerSessionsDataGrid").Reveal();
        window.FindNamed<DataGrid>("BrokerSessionsDataGrid").SelectedIndex = 0;
        window.FindNamed<Button>("DeleteSessionButton").Command!.Execute(null);
        await WaitAsync(() => monitor.Sessions.Count == 0);

        var clear = window.FindNamed<Button>("ClearRetainedButton");
        clear.Reveal();
        clear.Flyout!.ShowAt(clear);
        Dispatcher.UIThread.RunJobs();
        var confirm = ((Control)((Flyout)clear.Flyout).Content!).FindNamed<Button>("ConfirmClearRetainedButton");
        confirm.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
        await WaitAsync(() => monitor.RetainedMessages.Count == 0);
        await Assert.That((clear.Flyout.IsOpen, clear.IsEnabled)).IsEqualTo((false, false));

        window.FindNamed<Button>("BrokerStopButton").Command!.Execute(null);
        await WaitAsync(() => !monitor.IsRunning);
        window.Close();

        Task WaitAsync(Func<bool> condition) => Polling.WaitUntilAsync(() => Task.FromResult(condition()), cancellationToken);
    }

    /// <summary>Checks that the grid never selects a row that nobody has chosen, because the buttons act on the selected row.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SelectionNeverMovesToAnotherClientAsync()
    {
        await using var host = new ToolkitModelHost();
        var table = host.Model.EmbeddedBroker.Monitor.Clients;
        var clients = BrokerSamples.CreateSnapshot().Clients.Items;
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        var grid = window.FindNamed<DataGrid>(ClientsGrid);
        grid.Reveal();
        table.Show(clients, clients.Count, string.Empty);
        Dispatcher.UIThread.RunJobs();
        var chosen = table.Rows[0];
        grid.SelectedItem = chosen;
        table.Show([clients[1], clients[0]], clients.Count, string.Empty);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(table.Selected).IsSameReferenceAs(chosen);
        await Assert.That(grid.SelectedItem).IsSameReferenceAs(chosen);
        table.Show([clients[1]], 1, string.Empty);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(table.Selected).IsNull();
        await Assert.That(grid.SelectedItem).IsNull();
        await Assert.That(window.FindNamed<Button>("DisconnectClientButton").IsEnabled).IsFalse();
        window.Close();
    }

    /// <summary>Checks that the metrics tab offers either to read or to stop.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MetricsOfferOneActionAsync()
    {
        await using var host = new ToolkitModelHost();
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        RevealAll(window);
        var read = window.FindNamed<Button>("ReadSystemTopicsButton");
        var stop = window.FindNamed<Button>("StopSystemTopicsButton");
        await Assert.That((read.IsVisible, read.IsEnabled, stop.IsVisible)).IsEqualTo((true, false, false));
        host.Session.Outputs.ReportConnection(Models.ConnectionState.Connected, "Success", null, 0);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(read.IsEnabled).IsTrue();
        read.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        await Assert.That((read.IsVisible, stop.IsVisible)).IsEqualTo((false, true));
        stop.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        await Assert.That((read.IsVisible, stop.IsVisible)).IsEqualTo((true, false));
        window.Close();
    }

    /// <summary>Selects every tab of both areas once.</summary>
    /// <param name="window">The window.</param>
    private static void RevealAll(Window window)
    {
        window.FindNamed<TextBox>("SystemTopicsFilterTextBox").Reveal();
        window.FindNamed<NumericUpDown>("BrokerPortEditor").Reveal();
        foreach (var grid in window.FindNamed<TabControl>("BrokerTabs").FindAll<DataGrid>())
        {
            grid.Reveal();
        }
    }

    /// <summary>Reads the titles of the broker tabs.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The titles.</returns>
    private static List<string> FindTabHeaders(Window window)
    {
        List<string> headers = [];
        foreach (var tab in window.FindNamed<TabControl>("BrokerTabs").FindAll<TabItem>())
        {
            headers.Add($"{tab.Header}");
        }

        return headers;
    }
}
