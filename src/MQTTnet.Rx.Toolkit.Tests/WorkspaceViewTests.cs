// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.Views;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the areas of the workspace against a session without a network.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class WorkspaceViewTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The text of the buttons that add a property.</summary>
    private const string AddText = "Add property";

    /// <summary>The text of the buttons that remove a row.</summary>
    private const string RemoveText = "Remove";

    /// <summary>Checks that every tab and section renders with working bindings.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EveryAreaRendersWithoutBindingErrorsAsync()
    {
        using var sink = RecordingLogSink.Install();
        await using var host = new ToolkitModelHost();
        var model = host.Model;
        model.Connection.UserProperties.Add(new() { Name = "site", Value = "north" });
        model.Connection.EnhancedAuthenticationSteps.Add(new() { Data = "response" });
        _ = host.Session.Subscriptions.Store(new(Topic, MqttQualityOfServiceLevel.AtLeastOnce), MqttClientSubscribeResultCode.GrantedQoS1);
        host.Session.Outputs.Write(ToolkitLogLevel.Info, "Test", "entry");
        host.Session.Outputs.TopicIssues.OnNext(new(DateTimeOffset.UnixEpoch, Topic, TopicIssueKind.LeadingSlash, "detail"));
        host.Session.Outputs.ReportMessage(new(
            host.Session.Outputs.Snapshot(new MqttApplicationMessageBuilder().WithTopic(Topic).WithPayload("42").Build(), "Client received"),
            MessageOrigin.Client,
            null,
            null));
        model.SelectedMessage = model.Messages[0];
        model.DashboardTiles.Add(new(Topic, static _ => Task.CompletedTask, static _ => { }, static (_, _) => { }));
        var window = new MainWindow { ViewModel = model };
        window.Show();
        window.ExpandAll();
        var tabs = window.FindAll<TabControl>()[0];
        for (var index = 0; index < tabs.ItemCount; index++)
        {
            tabs.SelectedIndex = index;
            window.ExpandAll();
        }

        await Assert.That(sink.Problems).IsEmpty();
        await Assert.That(ShowsText(window, "Active, GrantedQoS1 (requested AtLeastOnce)")).IsTrue();
        await Assert.That(window.FindNamed<TextBlock>("BrokerStateTextBlock").Text).IsEqualTo("Running: False");
        await Assert.That(window.FindNamed<TabItem>("TwinCatTab").IsVisible).IsEqualTo(model.TwinCat.IsSupported);
        await Assert.That(window.FindAll<DashboardTileView>()).Count().IsEqualTo(1);
        window.Close();
    }

    /// <summary>Checks that the row buttons act on their own row.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RowButtonsRemoveTheirRowAsync()
    {
        await using var host = new ToolkitModelHost();
        var model = host.Model;
        var window = new MainWindow { ViewModel = model };
        window.Show();
        window.ExpandAll();
        window.FindAll<TabControl>()[0].SelectedIndex = 1;
        window.ExpandAll();
        foreach (var editor in window.FindAll<UserPropertiesEditor>())
        {
            Press(editor, AddText);
            Press(editor, RemoveText);
            Press(editor, AddText);
            await Assert.That(editor.ItemsSource!).Count().IsEqualTo(1);
            Press(editor, RemoveText);
            await Assert.That(editor.ItemsSource!).IsEmpty();
            await Assert.That(editor.AddCommand).IsNotNull();
            await Assert.That(editor.RemoveCommand).IsNotNull();
        }

        Press(window, "Add response step");
        await Assert.That(model.Connection.EnhancedAuthenticationSteps).Count().IsEqualTo(1);
        Press(window, "Remove step");
        await Assert.That(model.Connection.EnhancedAuthenticationSteps).IsEmpty();
        _ = host.Session.Subscriptions.Store(new(Topic, MqttQualityOfServiceLevel.AtLeastOnce), MqttClientSubscribeResultCode.GrantedQoS1);
        Dispatcher.UIThread.RunJobs();
        Press(window.FindNamed<ItemsControl>("SubscriptionsItemsControl"), RemoveText);
        await Assert.That(host.Session.Calls.Last).IsEqualTo($"Unsubscribe {Topic}");
        await Assert.That(model.SubscriptionList.Rows).IsEmpty();
        window.Close();
    }

    /// <summary>Checks that the property editor can be used without a markup binding.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PropertyEditorAcceptsAssignedCommandsAsync()
    {
        await using var host = new ToolkitModelHost();
        var connection = host.Model.Connection;
        var editor = new UserPropertiesEditor
        {
            ItemsSource = connection.UserProperties,
            AddCommand = host.Model.AddConnectionUserPropertyCommand,
            RemoveCommand = host.Model.RemoveConnectionUserPropertyCommand,
        };
        var window = new Window { Content = editor };
        window.Show();
        window.ExpandAll();
        Press(editor, AddText);
        await Assert.That(connection.UserProperties).Count().IsEqualTo(1);
        Dispatcher.UIThread.RunJobs();
        Press(editor, RemoveText);
        await Assert.That(connection.UserProperties).IsEmpty();
        window.Close();
    }

    /// <summary>Checks that numeric editors write into their view model.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task NumericEditorsWriteIntoOptionsAsync()
    {
        const int shown = 4999;
        const int port = 2883;
        const uint expiry = 90;
        await using var host = new ToolkitModelHost();
        var connection = host.Model.Connection;
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        window.ExpandAll();
        connection.EmbeddedServerPort = shown;
        Dispatcher.UIThread.RunJobs();
        FindNumber(window, shown).Value = port;
        FindNumber(window, connection.SessionExpirySeconds).Value = expiry;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(connection.EmbeddedServerPort).IsEqualTo(port);
        await Assert.That(connection.SessionExpirySeconds).IsEqualTo(expiry);
        window.Close();
    }

    /// <summary>Finds a numeric editor by its current value.</summary>
    /// <param name="window">The window.</param>
    /// <param name="value">The displayed value.</param>
    /// <returns>The editor.</returns>
    /// <exception cref="InvalidOperationException">No editor shows the value.</exception>
    private static NumericUpDown FindNumber(MainWindow window, decimal value)
    {
        foreach (var editor in window.FindAll<NumericUpDown>())
        {
            if (editor.Value == value)
            {
                return editor;
            }
        }

        throw new InvalidOperationException($"No editor shows {value}.");
    }

    /// <summary>Runs the command of a button.</summary>
    /// <param name="root">The control that contains the button.</param>
    /// <param name="content">The button text.</param>
    /// <exception cref="InvalidOperationException">No button has the text.</exception>
    private static void Press(Control root, string content)
    {
        foreach (var element in root.GetVisualDescendants())
        {
            if (element is not Button { Content: string text } button || text != content)
            {
                continue;
            }

            button.Command!.Execute(button.CommandParameter);
            Dispatcher.UIThread.RunJobs();
            return;
        }

        throw new InvalidOperationException($"The button {content} was not found.");
    }

    /// <summary>Determines whether a text is displayed.</summary>
    /// <param name="window">The window.</param>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when a text block shows the text.</returns>
    private static bool ShowsText(MainWindow window, string text)
    {
        foreach (var element in window.GetVisualDescendants())
        {
            if (element is TextBlock block && block.Text == text)
            {
                return true;
            }
        }

        return false;
    }
}
