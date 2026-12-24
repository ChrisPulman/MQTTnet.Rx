// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.SystemTopics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the table with the metrics of the connected broker.</summary>
public sealed class SystemTopicsViewModelTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The topic with the number of clients.</summary>
    private const string ClientsTopic = "$SYS/broker/clients/connected";

    /// <summary>Checks the explanation of every state and the values.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task StateExplainsNextStepAsync()
    {
        await using var host = new ToolkitModelHost();
        var metrics = host.Model.SystemTopics;
        host.Session.Outputs.ReportConnection(ConnectionState.Disconnected, "ConnectionRefused", null, 0);
        await Assert.That(metrics.State).StartsWith("Connect to a broker first.");
        await Assert.That(metrics.IsConnected).IsFalse();

        host.Session.Outputs.ReportConnection(ConnectionState.Connected, "Success", null, 0);
        await Assert.That(metrics.State).IsEqualTo("Select \"Read metrics\" to subscribe to $SYS/#.");
        await Assert.That(metrics.IsConnected).IsTrue();

        await metrics.ReadCommand.Execute().FirstAsync();
        await Assert.That(host.Session.Calls.Last).IsEqualTo("Subscribe $SYS/#");
        await Assert.That(metrics.IsSubscribed).IsTrue();
        await Assert.That(metrics.State).Contains("no value has arrived yet");

        Receive(host, ClientsTopic, "3", MessageOrigin.Client);
        Receive(host, ClientsTopic, "5", MessageOrigin.Client);
        Receive(host, ClientsTopic, "99", MessageOrigin.Broker);
        Receive(host, "plant/value", "1", MessageOrigin.Client);
        await Assert.That(metrics.Metrics.Rows).Count().IsEqualTo(1);
        await Assert.That((metrics.Metrics.Rows[0].Data.Value, metrics.Metrics.Rows[0].Data.Change)).IsEqualTo(("5", "+2"));
        await Assert.That(metrics.State).StartsWith("Subscribed to $SYS/#. The column Change");

        metrics.Filter = "version";
        await Assert.That(metrics.Metrics.Rows).IsEmpty();
        await Assert.That(metrics.Metrics.Note).IsEqualTo("0 of 1 values match the filter.");
        metrics.Filter = string.Empty;
        await Assert.That(metrics.Metrics.Note).IsEmpty();

        host.Session.Outputs.ReportConnection(ConnectionState.Disconnected, "ServerShuttingDown", null, 0);
        await Assert.That(metrics.State).IsEqualTo("Not connected. The table shows the last known values.");
        host.Session.Outputs.ReportConnection(ConnectionState.Connecting, "Retry", null, 1);
        await Assert.That(metrics.Metrics.Rows).Count().IsEqualTo(1);
        host.Session.Outputs.ReportConnection(ConnectionState.Connecting, "Requested", null, 0);
        await Assert.That(metrics.Metrics.Rows).IsEmpty();

        await metrics.StopCommand.Execute().FirstAsync();
        await Assert.That(host.Session.Calls.Last).IsEqualTo("Unsubscribe $SYS/#");
        await Assert.That(metrics.IsSubscribed).IsFalse();
    }

    /// <summary>Checks the hints about a refused subscription and about too many topics.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LimitsAreExplainedAsync()
    {
        await using var host = new ToolkitModelHost();
        var metrics = host.Model.SystemTopics;
        host.Session.Outputs.ReportConnection(ConnectionState.Connected, "Success", null, 0);
        var request = new SubscriptionRequest(SystemTopicsViewModel.TopicFilter, MqttQualityOfServiceLevel.AtMostOnce);
        _ = host.Session.Subscriptions.Store(new("plant/#", MqttQualityOfServiceLevel.AtMostOnce), MqttClientSubscribeResultCode.GrantedQoS0);
        _ = host.Session.Subscriptions.Store(request, MqttClientSubscribeResultCode.NotAuthorized);
        await Assert.That(metrics.IsSubscribed).IsFalse();
        await Assert.That(metrics.State).StartsWith("The broker refused $SYS/#: NotAuthorized. The access rules");

        _ = host.Session.Subscriptions.Store(request, MqttClientSubscribeResultCode.GrantedQoS0);
        for (var index = 0; index <= SystemTopicStore.Maximum; index++)
        {
            Receive(host, $"$SYS/custom/{index}", "1", MessageOrigin.Client);
        }

        await Assert.That(metrics.Metrics.Rows).Count().IsEqualTo(SystemTopicStore.Maximum);
        await Assert.That(metrics.State).IsEqualTo($"Subscribed to $SYS/#. Only the first {SystemTopicStore.Maximum:N0} topics are shown.");
    }

    /// <summary>Checks that many messages cause one update of the table.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UpdatesAreCombinedAsync()
    {
        const int messages = 100;
        using var callbacks = new Recording<Action>();
        await using var session = new FakeToolkitSession();
        await using var context = new ToolkitContext(session, TimeProvider.System, callbacks.Add);
        using var metrics = new SystemTopicsViewModel(context);
        var before = callbacks.Items.Length;
        for (var index = 0; index < messages; index++)
        {
            session.Outputs.ReportMessage(new(
                session.Outputs.Snapshot(new MqttApplicationMessageBuilder().WithTopic(ClientsTopic).WithPayload($"{index}").Build(), "Test"),
                MessageOrigin.Client,
                null,
                null));
        }

        await Assert.That(callbacks.Items).Count().IsEqualTo(before + 1);
        callbacks.Last();
        await Assert.That(metrics.Metrics.Rows[0].Data.Value).IsEqualTo("99");
    }

    /// <summary>Checks the complete path from the settings of the embedded broker to the table.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task MetricsOfEmbeddedBrokerArriveAsync(CancellationToken cancellationToken)
    {
        await using var scenario = await BrokerScenario.StartAsync(new() { SystemTopicInterval = TimeSpan.FromHours(1) }, TimeProvider.System, cancellationToken);
        using var messages = new Recording<ObservedMessage>(scenario.Session.Messages);
        await scenario.Session.ConnectAsync(LoopbackBroker.CreateOptions(scenario.Port).Build(), cancellationToken);
        await using var context = new ToolkitContext(scenario.Session, TimeProvider.System, static action => action());
        using var metrics = new SystemTopicsViewModel(context);
        await metrics.ReadCommand.Execute().FirstAsync(cancellationToken);
        const string last = "$SYS/broker/retained messages/count";
        _ = await messages.WaitForAsync(static item => item.Message.Topic == last, cancellationToken);
        await Polling.WaitUntilAsync(() => Task.FromResult(metrics.Metrics.Count == SystemTopicPublisher.CreateTopics(BrokerSamples.CreateSnapshot().Statistics, default).Length), cancellationToken);
        await Assert.That(metrics.Metrics.Rows[0].Data.Value).StartsWith("MQTTnet 5.");
    }

    /// <summary>Delivers a message.</summary>
    /// <param name="host">The view model and its session.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="origin">Whether the client or the embedded broker received the message.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Receive(ToolkitModelHost host, string topic, string payload, MessageOrigin origin) => host.Session.Outputs.ReportMessage(new(
        host.Session.Outputs.Snapshot(new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(payload).Build(), "Test"),
        origin,
        null,
        null));
}
