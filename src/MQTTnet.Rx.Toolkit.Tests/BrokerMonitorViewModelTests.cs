// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the tables of the embedded broker with real clients on the UI thread.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class BrokerMonitorViewModelTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The client used by the tests.</summary>
    private const string Client = "plc";

    /// <summary>The topics of the retained messages.</summary>
    private static readonly string[] Topics = ["a", "b", "c"];

    /// <summary>Checks the tables, the actions of the user, the filter and the stop of the broker.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task TablesFollowBrokerAsync(CancellationToken cancellationToken)
    {
        await using var scenario = await BrokerScenario.StartAsync(new() { PersistentSessions = true }, TimeProvider.System, cancellationToken);
        await using var context = CreateContext(scenario, TimeProvider.System);
        using var monitor = new BrokerMonitorViewModel(context);
        var client = await scenario.ConnectAsync(
            Client,
            static builder => builder.WithCleanStart(false).WithSessionExpiryInterval(uint.MaxValue),
            cancellationToken);
        _ = await client.SubscribeAsync("plant/#", MqttQualityOfServiceLevel.AtMostOnce, cancellationToken);
        foreach (var topic in Topics)
        {
            var message = new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload("1").WithRetainFlag().WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build();
            _ = await client.PublishAsync(message, cancellationToken);
        }

        await WaitAsync(() => monitor.RetainedMessages.Count == Topics.Length && monitor.Problems.Count == Topics.Length);
        await Assert.That(monitor.IsRunning).IsTrue();
        await Assert.That(monitor.Clients.Rows[0].Data.ClientId).IsEqualTo(Client);
        await Assert.That(monitor.Subscriptions.Rows[0].Data.TopicFilter).IsEqualTo("plant/#");
        await Assert.That(monitor.Load).StartsWith("Clients: 1, sessions: 1, subscriptions: 1, retained messages: 3");
        await Assert.That(monitor.ProblemSummary).Contains("3 messages without a subscriber");

        monitor.Filter = " c ";
        await WaitAsync(() => monitor.RetainedMessages.Rows.Count == 1);
        await Assert.That(monitor.RetainedMessages.Note).IsNotEmpty();
        monitor.RetainedMessages.Selected = monitor.RetainedMessages.Rows[0];
        await monitor.DeleteRetainedMessageCommand.Execute().FirstAsync(cancellationToken);
        await WaitAsync(() => monitor.RetainedMessages.Rows.Count == 0);
        monitor.Filter = string.Empty;
        await WaitAsync(() => monitor.RetainedMessages.Rows.Count > 1);
        await monitor.ClearRetainedMessagesCommand.Execute().FirstAsync(cancellationToken);
        await WaitAsync(() => monitor.RetainedMessages.Count == 0);
        await monitor.ClearProblemsCommand.Execute().FirstAsync(cancellationToken);
        await WaitAsync(() => monitor.Problems.Count == 0);

        monitor.Clients.Selected = monitor.Clients.Rows[0];
        await monitor.DisconnectClientCommand.Execute().FirstAsync(cancellationToken);
        await WaitAsync(() => monitor.Clients.Count == 0);
        monitor.Sessions.Selected = monitor.Sessions.Rows[0];
        await monitor.DeleteSessionCommand.Execute().FirstAsync(cancellationToken);
        await WaitAsync(() => monitor.Sessions.Count == 0);

        await scenario.Session.StopEmbeddedServerAsync(cancellationToken);
        await WaitAsync(() => !monitor.IsRunning);
        await Assert.That(monitor.State).IsEqualTo("Stopped");
        await Assert.That(monitor.Load).StartsWith("Start the broker");
        await monitor.ClearProblemsCommand.Execute().FirstAsync(cancellationToken);
        monitor.Filter = Client;
        await Assert.That(context.Operations.Status).IsEqualTo("Delete session complete");

        Task WaitAsync(Func<bool> condition) => Polling.WaitUntilAsync(() => Task.FromResult(condition()), cancellationToken);
    }

    /// <summary>Checks that the tables are updated regularly and that actions without a selected row change nothing.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task TablesAreUpdatedRegularlyAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        await using var scenario = await BrokerScenario.StartAsync(new(), TimeProvider.System, cancellationToken);
        await using var context = CreateContext(scenario, clock);
        using var monitor = new BrokerMonitorViewModel(context);
        await clock.WaitForTimerAsync(BrokerMonitorViewModel.RefreshPause, cancellationToken);
        await Polling.WaitUntilAsync(() => Task.FromResult(monitor.Load.StartsWith("Clients: 0", StringComparison.Ordinal)), cancellationToken);
        _ = await scenario.ConnectAsync(Client, static _ => { }, cancellationToken);
        await Polling.WaitUntilAsync(
            () =>
            {
                clock.Advance(BrokerMonitorViewModel.RefreshPause);
                return Task.FromResult(monitor.Clients.Count == 1);
            },
            cancellationToken);
        await monitor.DisconnectClientCommand.Execute().FirstAsync(cancellationToken);
        await monitor.DeleteSessionCommand.Execute().FirstAsync(cancellationToken);
        await monitor.DeleteRetainedMessageCommand.Execute().FirstAsync(cancellationToken);
        await Assert.That((await scenario.Monitor.CaptureAsync(string.Empty)).Clients.Total).IsEqualTo(1);
        await Assert.That(context.Operations.Status).IsEqualTo("Disconnected");
    }

    /// <summary>Checks that a state that arrives before its broker or after its end is not shown.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task LateStateIsIgnoredAsync(CancellationToken cancellationToken)
    {
        await using var scenario = await BrokerScenario.StartAsync(new(), TimeProvider.System, cancellationToken);
        using var callbacks = new Recording<Action>();
        await using var context = new ToolkitContext(scenario.Session, TimeProvider.System, callbacks.Add);
        using var monitor = new BrokerMonitorViewModel(context);
        var show = callbacks.Items[0];
        const int drain = 1;
        await Polling.WaitUntilAsync(() => Task.FromResult(callbacks.Items.Length > drain), cancellationToken);
        callbacks.Items[drain]();
        await Assert.That(monitor.Load).StartsWith("Start the broker");
        show();
        await Assert.That(monitor.IsRunning).IsTrue();
        await Assert.That(monitor.Load).IsEmpty();
    }

    /// <summary>Checks that a failed update is logged and that the updates continue.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task FailedUpdateIsLoggedAsync(CancellationToken cancellationToken)
    {
        const int failing = 2;
        var clock = new ManualTimeProvider();
        await using var scenario = await BrokerScenario.StartAsync(new(), TimeProvider.System, cancellationToken);
        var calls = 0;
        await using var context = new ToolkitContext(
            scenario.Session,
            clock,
            action =>
            {
                if (Interlocked.Increment(ref calls) == failing)
                {
                    throw new IOException("window closed");
                }

                action();
            });
        using var monitor = new BrokerMonitorViewModel(context);
        await Polling.WaitUntilAsync(() => Task.FromResult(context.Log.Entries.Count > 0), cancellationToken);
        var entry = context.Log.Entries[0];
        await Assert.That((entry.Source, entry.Message)).IsEqualTo(("Broker monitor", "window closed"));
    }

    /// <summary>Creates the services of a view model on the UI thread.</summary>
    /// <param name="scenario">The running broker.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <returns>The services.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ToolkitContext CreateContext(BrokerScenario scenario, TimeProvider timeProvider) =>
        new(scenario.Session, timeProvider, static action => Avalonia.Threading.Dispatcher.UIThread.Post(action));
}
