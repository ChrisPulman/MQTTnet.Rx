// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.SystemTopics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the meaning, the storage and the publication of system topics.</summary>
public sealed class SystemTopicTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The topic with the version of a broker.</summary>
    private const string VersionTopic = "$SYS/broker/version";

    /// <summary>The topic with the number of clients.</summary>
    private const string ClientsTopic = "$SYS/broker/clients/connected";

    /// <summary>The time between two publications.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    /// <summary>Checks topics of several brokers.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="group">The expected group.</param>
    /// <param name="name">The expected name.</param>
    /// <param name="unit">The expected unit.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("$SYS/broker/clients/connected", (int)SystemMetricGroup.Clients, "Clients connected", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/broker/bytes/received", (int)SystemMetricGroup.Traffic, "Bytes received", (int)SystemMetricUnit.Bytes)]
    [Arguments("$SYS/broker/uptime", (int)SystemMetricGroup.Broker, "Uptime", (int)SystemMetricUnit.Seconds)]
    [Arguments("$SYS/broker/retained messages/count", (int)SystemMetricGroup.Messages, "Retained messages", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/broker/messages/received", (int)SystemMetricGroup.Traffic, "Control packets received", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/broker/load/messages/sent/1min", (int)SystemMetricGroup.Load, "Messages sent per minute, average of 1 minute", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/broker/load/bytes/sent/15min", (int)SystemMetricGroup.Load, "Bytes sent per minute, average of 15 minutes", (int)SystemMetricUnit.Bytes)]
    [Arguments("$SYS/broker/load/custom", (int)SystemMetricGroup.Other, "Load custom", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/broker/connection/site-b/state", (int)SystemMetricGroup.Bridges, "Bridge site-b", (int)SystemMetricUnit.ConnectionState)]
    [Arguments("$SYS/broker/connection/site-b/name", (int)SystemMetricGroup.Other, "Connection site-b name", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/broker/messages/publish/received", (int)SystemMetricGroup.Messages, "Published messages received", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/brokers", (int)SystemMetricGroup.Broker, "Cluster nodes", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/uptime", (int)SystemMetricGroup.Broker, "Uptime", (int)SystemMetricUnit.Milliseconds)]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/version", (int)SystemMetricGroup.Broker, "Broker version", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/stats/connections/count", (int)SystemMetricGroup.Clients, "Clients connected", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/metrics/messages/received", (int)SystemMetricGroup.Messages, "Published messages received", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/metrics/packets/connack/auth_error", (int)SystemMetricGroup.Traffic, "Packets connack auth error", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/custom/value", (int)SystemMetricGroup.Other, "Custom value", (int)SystemMetricUnit.Count)]
    [Arguments("$SYS/", (int)SystemMetricGroup.Other, "", (int)SystemMetricUnit.Count)]
    public async Task TopicsAreExplainedAsync(string topic, int group, string name, int unit) => await Assert.That(SystemTopicCatalog.Describe(topic))
        .IsEqualTo(new((SystemMetricGroup)group, name, (SystemMetricUnit)unit));

    /// <summary>Checks which topics report a single client.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="summary">The expected topic for all clients, or an empty string.</param>
    /// <param name="clientId">The expected client identifier.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/clients/line/7/connected", "$SYS/brokers/emqx@127.0.0.1/clients/+/connected", "line/7")]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/clients/plc/disconnected", "$SYS/brokers/emqx@127.0.0.1/clients/+/disconnected", "plc")]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/clients/plc/subscribed", "", "")]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/clients/connected", "", "")]
    [Arguments("$SYS/brokers/emqx@127.0.0.1/version", "", "")]
    [Arguments("$SYS/broker/clients/plc/connected", "", "")]
    public async Task ClientEventsAreCombinedAsync(string topic, string summary, string clientId)
    {
        var isEvent = SystemTopicCatalog.TryGetClientEvent(topic, out var actualSummary, out var actualClientId);
        await Assert.That((isEvent, actualSummary, actualClientId)).IsEqualTo((clientId.Length > 0, summary, clientId));
    }

    /// <summary>Checks how values are shown.</summary>
    /// <param name="payload">The payload.</param>
    /// <param name="unit">The unit.</param>
    /// <param name="expected">The expected text in the invariant culture.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("1234567", (int)SystemMetricUnit.Count, "1,234,567")]
    [Arguments("12.345", (int)SystemMetricUnit.Count, "12.35")]
    [Arguments("2.0.22", (int)SystemMetricUnit.Count, "2.0.22")]
    [Arguments("1536", (int)SystemMetricUnit.Bytes, "1.5 KB")]
    [Arguments("90061 seconds", (int)SystemMetricUnit.Seconds, "1 days 01:01:01")]
    [Arguments("61000", (int)SystemMetricUnit.Milliseconds, "0 days 00:01:01")]
    [Arguments("-1", (int)SystemMetricUnit.Seconds, "-1")]
    [Arguments("1e30", (int)SystemMetricUnit.Seconds, "1e30")]
    [Arguments("2 hours", (int)SystemMetricUnit.Seconds, "2 hours")]
    [Arguments("1", (int)SystemMetricUnit.ConnectionState, "Connected")]
    [Arguments("0", (int)SystemMetricUnit.ConnectionState, "Not connected")]
    public async Task ValuesHaveUnitAsync(string payload, int unit, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var number = SystemMetricFormat.Parse(payload, (SystemMetricUnit)unit);
            await Assert.That(SystemMetricFormat.FormatValue(payload, number, (SystemMetricUnit)unit)).IsEqualTo(expected);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>Checks how the difference between two values is shown.</summary>
    /// <param name="previous">The previous number.</param>
    /// <param name="current">The current number.</param>
    /// <param name="unit">The unit.</param>
    /// <param name="expected">The expected text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(5D, 7D, (int)SystemMetricUnit.Count, "+2")]
    [Arguments(7D, 5D, (int)SystemMetricUnit.Count, "-2")]
    [Arguments(5D, 5D, (int)SystemMetricUnit.Count, "0")]
    [Arguments(5D, 7D, (int)SystemMetricUnit.Bytes, "+2 B")]
    [Arguments(7D, 5D, (int)SystemMetricUnit.Bytes, "-2 B")]
    [Arguments(5D, 7D, (int)SystemMetricUnit.Seconds, "")]
    [Arguments(null, 7D, (int)SystemMetricUnit.Count, "")]
    [Arguments(5D, null, (int)SystemMetricUnit.Count, "")]
    public async Task ChangeHasSignAsync(double? previous, double? current, int unit, string expected) =>
        await Assert.That(SystemMetricFormat.FormatChange(previous, current, (SystemMetricUnit)unit)).IsEqualTo(expected);

    /// <summary>Checks the order, the changes, the filter and the removal of stored values.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task StoreKeepsLatestValuesAsync()
    {
        var store = new SystemTopicStore();
        store.Record(CreateMessage(ClientsTopic, "3"));
        store.Record(CreateMessage("$SYS/broker/clients/total", "9"));
        store.Record(CreateMessage(ClientsTopic, "5"));
        store.Record(CreateMessage(VersionTopic, "mosquitto version 2.0.22"));
        store.Record(CreateMessage("$SYS/brokers/a/version", "5.8.1"));
        store.Record(CreateMessage("$SYS/brokers/a/clients/plc/connected", "{}"));
        store.Record(CreateMessage("$SYS/brokers/a/clients/panel/connected", "{}"));
        store.Record(CreateMessage("$SYS/brokers/a/clients/plc/disconnected", "{}"));
        var (metrics, total, isFull) = store.Capture(string.Empty);
        await Assert.That(Array.ConvertAll([.. metrics], static metric => (metric.Name, metric.Value, metric.Change))).IsEquivalentTo(
            new[]
            {
                ("Broker version", "mosquitto version 2.0.22", string.Empty),
                ("Broker version", "5.8.1", string.Empty),
                ("Clients connected", "5", "+2"),
                ("Clients total", "9", string.Empty),
                ("Last connected client", "panel", string.Empty),
                ("Last disconnected client", "plc", string.Empty),
            },
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(total).IsEqualTo(metrics.Count);
        await Assert.That(isFull).IsFalse();
        await Assert.That(store.Capture("MOSQ").Metrics[0].Topic).IsEqualTo(VersionTopic);
        await Assert.That(store.Capture("clients/total").Metrics[0].Value).IsEqualTo("9");
        await Assert.That(store.Capture("last connected").Metrics).Count().IsEqualTo(1);
        store.Clear();
        store.Record(CreateMessage(ClientsTopic, "6"));
        await Assert.That(store.Capture(string.Empty).Metrics[0].Change).IsEmpty();
    }

    /// <summary>Checks that a broker cannot fill the memory with topics.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task StoreIsLimitedAsync()
    {
        var store = new SystemTopicStore();
        for (var index = 0; index <= SystemTopicStore.Maximum; index++)
        {
            store.Record(CreateMessage($"$SYS/custom/{index}", "1"));
        }

        store.Record(CreateMessage("$SYS/custom/0", "2"));
        var (_, total, isFull) = store.Capture(string.Empty);
        await Assert.That(total).IsEqualTo(SystemTopicStore.Maximum);
        await Assert.That(isFull).IsTrue();
        await Assert.That(store.Capture("custom/0").Metrics[0].Value).IsEqualTo("2");
        store.Clear();
        await Assert.That(store.Capture(string.Empty).IsFull).IsFalse();
    }

    /// <summary>Checks that the embedded broker publishes at once for a new subscriber and then regularly, without counting its own messages.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task EmbeddedBrokerPublishesAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        await using var scenario = await BrokerScenario.StartAsync(new() { SystemTopicInterval = Interval }, clock, cancellationToken);
        using var observed = new Recording<ObservedMessage>(scenario.Session.Messages);
        using var received = new Recording<(string Topic, string Payload)>();
        var client = await scenario.ConnectAsync("panel", static _ => { }, cancellationToken);
        client.ApplicationMessageReceivedAsync += args =>
        {
            received.Add((args.ApplicationMessage.Topic, args.ApplicationMessage.ConvertPayloadToString()));
            return Task.CompletedTask;
        };
        _ = await client.SubscribeAsync("other", cancellationToken: cancellationToken);
        _ = await client.SubscribeAsync("$SYS/#", cancellationToken: cancellationToken);
        await Assert.That((await received.WaitForAsync(static item => item.Topic == VersionTopic, cancellationToken)).Payload).StartsWith("MQTTnet 5.");
        await Assert.That((await received.WaitForAsync(static item => item.Topic == ClientsTopic, cancellationToken)).Payload).IsEqualTo("1");
        await clock.WaitForTimerAsync(Interval, cancellationToken);
        clock.Advance(Interval);
        _ = await received.WaitForAsync(static item => item is { Topic: "$SYS/broker/uptime", Payload: "10 seconds" }, cancellationToken);
        await Assert.That(observed.Items).IsEmpty();
        await Assert.That((await scenario.Monitor.CaptureAsync(string.Empty)).Statistics.Incidents).IsEqualTo(default(BrokerIncidentTotals));
    }

    /// <summary>Checks that a publication during the stop of the broker is no failure and that another problem is reported.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task PublisherIgnoresStoppedBrokerAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        using var failures = new Recording<Exception>();
        using var server = new MQTTnet.Server.MqttServerFactory().CreateMqttServer(new MQTTnet.Server.MqttServerOptionsBuilder().Build());
        using var monitor = new BrokerMonitor(server, clock);
        using var publisher = new SystemTopicPublisher(server, monitor, Interval, clock, failures.Add);
        clock.Advance(Interval);
        await clock.WaitForTimerAsync(Interval, cancellationToken);
        await Assert.That(failures.Items).IsEmpty();
    }

    /// <summary>Checks that a failed publication is logged.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task FailedPublicationIsLoggedAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        await using var session = new MqttToolkitSessionService(clock);
        using var log = new Recording<MqttLogEntry>(session.Log);
        var options = BrokerScenario.CreateOptions(new() { SystemTopicInterval = Interval }) with
        {
            Prepare = static server => server.InterceptingPublishAsync += static _ => throw new FormatException("rejected"),
        };
        await session.StartEmbeddedServerAsync(options, cancellationToken);
        await clock.WaitForTimerAsync(Interval, cancellationToken);
        clock.Advance(Interval);
        var entry = await log.WaitForAsync(static entry => entry.Level == ToolkitLogLevel.Error, cancellationToken);
        await Assert.That(entry.Message).IsEqualTo("The system topics could not be published: rejected");
    }

    /// <summary>Creates a received message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ReceivedMqttMessage CreateMessage(string topic, string payload)
    {
        using var outputs = new MQTTnet.Rx.Toolkit.Monitoring.SessionOutputs(TimeProvider.System);
        return outputs.Snapshot(new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(payload).Build(), "Test");
    }
}
