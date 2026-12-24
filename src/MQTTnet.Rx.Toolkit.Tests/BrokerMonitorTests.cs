// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the monitor and the settings of the embedded broker with real clients.</summary>
public sealed class BrokerMonitorTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The client that publishes.</summary>
    private const string Publisher = "plc";

    /// <summary>The client that subscribes.</summary>
    private const string Subscriber = "panel";

    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The user name used by the tests.</summary>
    private const string UserName = "operator";

    /// <summary>The password used by the tests.</summary>
    private const string Password = "secret";

    /// <summary>A password that the broker refuses.</summary>
    private const string WrongPassword = "guess";

    /// <summary>Checks clients, sessions, subscriptions, retained messages and their filter.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task SnapshotDescribesBrokerAsync(CancellationToken cancellationToken)
    {
        const uint expiry = 60;
        const string payload = "42";
        await using var scenario = await StartAsync(new() { PersistentSessions = true }, cancellationToken);
        var publisher = await scenario.ConnectAsync(Publisher, static builder => builder.WithCredentials(UserName), cancellationToken);
        var subscriber = await scenario.ConnectAsync(
            Subscriber,
            static builder => builder.WithCleanStart(false).WithSessionExpiryInterval(expiry),
            cancellationToken);
        _ = await subscriber.SubscribeAsync(new MqttTopicFilterBuilder().WithTopic("plant/#").WithAtLeastOnceQoS().WithNoLocal().Build(), cancellationToken);
        _ = await publisher.PublishAsync(CreateMessage(payload, true), cancellationToken);
        await subscriber.DisconnectAsync(cancellationToken: cancellationToken);
        var snapshot = await scenario.WaitForAsync(static state => state.Sessions.Total > state.Clients.Total, cancellationToken);

        var client = snapshot.Clients.Items[0];
        await Assert.That(snapshot.Clients.Total).IsEqualTo(1);
        await Assert.That((client.ClientId, client.UserName, client.Protocol)).IsEqualTo((Publisher, UserName, "5.0"));
        await Assert.That(client.Address).StartsWith("127.0.0.1:");
        await Assert.That((client.MessagesReceived, client.MessagesSent)).IsEqualTo((1, 0));
        await Assert.That(client.BytesReceived).IsGreaterThan(client.BytesSent);
        await Assert.That(client.LastPacketAt).IsGreaterThanOrEqualTo(client.ConnectedAt.AddSeconds(-1));

        var offline = snapshot.Sessions.Items[0];
        await Assert.That((offline.ClientId, offline.Expiry, offline.Subscriptions)).IsEqualTo((Subscriber, "After 00:01:00", 1));
        await Assert.That(offline.State).StartsWith("Offline since ");
        await Assert.That(snapshot.Sessions.Items[1].State).IsEqualTo("Connected");
        await Assert.That(snapshot.Subscriptions.Items).IsEquivalentTo(new[] { new BrokerSubscriptionInfo(Subscriber, "plant/#", 1, "no local") });
        await Assert.That(snapshot.RetainedMessages.Items).IsEquivalentTo(new[] { new BrokerRetainedMessageInfo(Topic, payload, payload.Length, 1) });
        await Assert.That(snapshot.Statistics.MaximumClients).IsEqualTo(snapshot.Sessions.Total);
        await Assert.That(snapshot.Statistics.Subscriptions).IsEqualTo(1);

        var filtered = await scenario.Monitor.CaptureAsync(Publisher);
        await Assert.That((filtered.Clients.Matches, filtered.Sessions.Matches, filtered.Subscriptions.Matches, filtered.RetainedMessages.Matches)).IsEqualTo((1, 1, 0, 0));
        await Assert.That((await scenario.Monitor.CaptureAsync(UserName)).Clients.Matches).IsEqualTo(1);
        await Assert.That((await scenario.Monitor.CaptureAsync("127.0")).Clients.Matches).IsEqualTo(1);
        await Assert.That((await scenario.Monitor.CaptureAsync("PLANT")).Subscriptions.Matches).IsEqualTo(1);
    }

    /// <summary>Checks that the traffic of ended connections stays in the totals.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task TotalsIncludeEndedConnectionsAsync(CancellationToken cancellationToken)
    {
        await using var scenario = await StartAsync(new(), cancellationToken);
        var first = await scenario.ConnectAsync(Publisher, static _ => { }, cancellationToken);
        _ = await first.PublishAsync(CreateMessage("a", false), cancellationToken);
        await first.DisconnectAsync(cancellationToken: cancellationToken);
        var before = await scenario.WaitForAsync(static state => state.Clients.Total == 0, cancellationToken);
        var second = await scenario.ConnectAsync(Publisher, static _ => { }, cancellationToken);
        _ = await second.PublishAsync(CreateMessage("b", false), cancellationToken);
        var after = await scenario.WaitForAsync(static state => state.Clients.Total == 1, cancellationToken);
        await Assert.That(before.Statistics.Traffic.MessagesReceived).IsEqualTo(1);
        await Assert.That(after.Statistics.Traffic.MessagesReceived).IsEqualTo(before.Statistics.Traffic.MessagesReceived + 1);
        await Assert.That(after.Statistics.Traffic.PacketsReceived).IsGreaterThan(before.Statistics.Traffic.PacketsReceived);
        await Assert.That(after.Statistics.Traffic.BytesReceived).IsGreaterThan(before.Statistics.Traffic.BytesReceived);
        await Assert.That(after.Clients.Items[0].MessagesReceived).IsEqualTo(1);
        await Assert.That(after.Statistics.MaximumClients).IsEqualTo(1);
    }

    /// <summary>Checks refused connections with and without credentials.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task DeniedConnectionsAreReportedAsync(CancellationToken cancellationToken)
    {
        await using var scenario = await StartAsync(new() { Credentials = new(UserName, Password) }, cancellationToken);
        var wrong = await ConnectAndFailAsync(static builder => builder.WithCredentials(UserName, WrongPassword));
        var missing = await ConnectAndFailAsync(static _ => { });
        _ = await scenario.ConnectAsync(Subscriber, static builder => builder.WithCredentials(UserName, Password), cancellationToken);
        await Assert.That(wrong).IsEqualTo(MqttClientConnectResultCode.BadUserNameOrPassword);
        await Assert.That(missing).IsEqualTo(MqttClientConnectResultCode.BadUserNameOrPassword);
        var problems = (await scenario.Monitor.CaptureAsync(string.Empty)).Incidents;
        await Assert.That(problems.Total).IsEqualTo(new[] { wrong, missing }.Length);
        await Assert.That(problems.Items[0].Kind).IsEqualTo(BrokerIncidentKind.ConnectionDenied);
        await Assert.That(problems.Items[0].Detail).StartsWith("Without a user name from 127.0.0.1: BadUserNameOrPassword");
        await Assert.That(problems.Items[1].Detail).StartsWith($"User {UserName} from 127.0.0.1: BadUserNameOrPassword");
        await Assert.That(problems.Items[1].Detail).DoesNotContain(WrongPassword);

        async Task<MqttClientConnectResultCode> ConnectAndFailAsync(Action<MqttClientOptionsBuilder> configure)
        {
            var client = scenario.CreateClient();
            var builder = LoopbackBroker.CreateOptions(scenario.Port).WithClientId(Publisher);
            configure(builder);
            return (await client.ConnectAsync(builder.Build(), cancellationToken)).ResultCode;
        }
    }

    /// <summary>Checks that an MQTT 5 client receives an identifier and that the refusal of an MQTT 3 client without one is reported.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ClientsWithoutIdentifierAreHandledAsync(CancellationToken cancellationToken)
    {
        await using var scenario = await StartAsync(new(), cancellationToken);
        _ = await scenario.ConnectAsync(string.Empty, static _ => { }, cancellationToken);
        await Assert.That((await scenario.Monitor.CaptureAsync(string.Empty)).Clients.Items[0].ClientId).StartsWith("auto-");

        var old = scenario.CreateClient();
        var options = LoopbackBroker.CreateOptions(scenario.Port).WithClientId(string.Empty).WithProtocolVersion(MqttProtocolVersion.V311).Build();
        try
        {
            _ = await old.ConnectAsync(options, cancellationToken);
        }
        catch (MqttCommunicationException)
        {
            // The broker closes the connection.
        }

        await Assert.That(old.IsConnected).IsFalse();
        var problems = (await scenario.Monitor.CaptureAsync(string.Empty)).Incidents;
        await Assert.That(problems.Items[0].Detail).Contains("ClientIdentifierNotValid");
    }

    /// <summary>Checks both strategies for a full queue, clients with the same identifier and messages without a subscriber.</summary>
    /// <param name="strategy">The strategy.</param>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    [Arguments(MqttPendingMessagesOverflowStrategy.DropNewMessage)]
    [Arguments(MqttPendingMessagesOverflowStrategy.DropOldestQueuedMessage)]
    public async Task ProblemsAreReportedAsync(MqttPendingMessagesOverflowStrategy strategy, CancellationToken cancellationToken)
    {
        const int limit = 2;
        const int messages = 5;
        await using var scenario = await StartAsync(new() { MaxPendingMessages = limit, OverflowStrategy = strategy, PersistentSessions = true }, cancellationToken);
        var publisher = await scenario.ConnectAsync(Publisher, static _ => { }, cancellationToken);
        _ = await publisher.PublishAsync(CreateMessage("unread", false), cancellationToken);
        var subscriber = await scenario.ConnectAsync(
            Subscriber,
            static builder => builder.WithCleanStart(false).WithSessionExpiryInterval(uint.MaxValue),
            cancellationToken);
        _ = await subscriber.SubscribeAsync(Topic, MqttQualityOfServiceLevel.AtLeastOnce, cancellationToken);
        await subscriber.DisconnectAsync(cancellationToken: cancellationToken);
        _ = await scenario.WaitForAsync(static state => state.Clients.Total == 1, cancellationToken);
        for (var index = 0; index < messages; index++)
        {
            _ = await publisher.PublishAsync(CreateMessage("full", false), cancellationToken);
        }

        _ = await scenario.ConnectAsync(Publisher, static _ => { }, cancellationToken);
        var snapshot = await scenario.WaitForAsync(static state => state.Statistics.Incidents.ClientsReplaced == 1, cancellationToken);
        await Assert.That(snapshot.Statistics.Incidents).IsEqualTo(new(0, 1, messages - limit, 1));
        await Assert.That(snapshot.Sessions.Items[0].PendingMessages).IsEqualTo(limit);
        var problems = snapshot.Incidents.Items;
        await Assert.That(problems[0].Detail).IsEqualTo("The previous connection came from 127.0.0.1");
        await Assert.That((problems[1].Kind, problems[1].ClientId, problems[1].Detail)).IsEqualTo((BrokerIncidentKind.MessageDropped, Subscriber, Topic));
        await Assert.That((problems[^1].Kind, problems[^1].ClientId, problems[^1].Detail)).IsEqualTo((BrokerIncidentKind.NoSubscriber, Publisher, Topic));
        await Assert.That((await scenario.Monitor.CaptureAsync(Subscriber)).Incidents.Matches).IsEqualTo(1);
        scenario.Monitor.ClearIncidents();
        await Assert.That((await scenario.Monitor.CaptureAsync(string.Empty)).Incidents.Total).IsEqualTo(0);
    }

    /// <summary>Checks the changes that a user can make.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task UserCanChangeBrokerStateAsync(CancellationToken cancellationToken)
    {
        await using var scenario = await StartAsync(new() { PersistentSessions = true }, cancellationToken);
        var client = await scenario.ConnectAsync(
            Publisher,
            static builder => builder.WithCleanStart(false).WithSessionExpiryInterval(uint.MaxValue),
            cancellationToken);
        var disconnected = new TaskCompletionSource<MqttClientDisconnectedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.DisconnectedAsync += args =>
        {
            _ = disconnected.TrySetResult(args);
            return Task.CompletedTask;
        };
        foreach (var topic in (string[])["a", "b", "c"])
        {
            var message = CreateMessage("1", true);
            message.Topic = topic;
            _ = await client.PublishAsync(message, cancellationToken);
        }

        await scenario.Monitor.DeleteRetainedMessageAsync("b");
        var retained = (await scenario.Monitor.CaptureAsync(string.Empty)).RetainedMessages.Items;
        await Assert.That((retained[0].Topic, retained[^1].Topic)).IsEqualTo(("a", "c"));
        await scenario.Monitor.DeleteRetainedMessagesAsync();
        await Assert.That((await scenario.Monitor.CaptureAsync(string.Empty)).RetainedMessages.Total).IsEqualTo(0);

        await scenario.Monitor.DisconnectAsync(Publisher);
        await Assert.That((await disconnected.Task.WaitAsync(cancellationToken)).Reason).IsEqualTo(MqttClientDisconnectReason.AdministrativeAction);
        _ = await scenario.WaitForAsync(static state => state is { Clients.Total: 0, Sessions.Total: 1 }, cancellationToken);
        await scenario.Monitor.DeleteSessionAsync(Publisher);
        _ = await scenario.WaitForAsync(static state => state.Sessions.Total == 0, cancellationToken);
    }

    /// <summary>Checks that retained messages survive a restart when they have a file.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RetainedMessagesSurviveRestartAsync(CancellationToken cancellationToken)
    {
        using var directory = new TemporaryDirectory();
        var settings = new BrokerSettings { RetainedMessageFile = directory.CreateFilePath("retained.json") };
        await using var scenario = await StartAsync(settings, cancellationToken);
        var client = await scenario.ConnectAsync(Publisher, static _ => { }, cancellationToken);
        _ = await client.PublishAsync(CreateMessage("kept", true), cancellationToken);
        var options = scenario.Session.Broker!.Options;
        await scenario.Session.StopEmbeddedServerAsync(cancellationToken);
        await scenario.Session.StartEmbeddedServerAsync(options, cancellationToken);
        await Assert.That((await scenario.Monitor.CaptureAsync(string.Empty)).RetainedMessages.Items[0].Payload).IsEqualTo("kept");
    }

    /// <summary>Checks that clients receive the announced limits.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task LimitsAreAnnouncedAsync(CancellationToken cancellationToken)
    {
        const ushort receiveMaximum = 7;
        await using var scenario = await StartAsync(new() { Capabilities = new() { ReceiveMaximum = receiveMaximum } }, cancellationToken);
        var client = scenario.CreateClient();
        var result = await client.ConnectAsync(LoopbackBroker.CreateOptions(scenario.Port).Build(), cancellationToken);
        await Assert.That(result.ReceiveMaximum).IsEqualTo(receiveMaximum);
    }

    /// <summary>Checks that an expired retained message is removed and logged.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ExpiryIsLoggedAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        await using var scenario = await BrokerScenario.StartAsync(new(), clock, cancellationToken);
        using var log = new Recording<MqttLogEntry>(scenario.Session.Log);
        var client = await scenario.ConnectAsync(Publisher, static _ => { }, cancellationToken);
        var message = CreateMessage("1", true);
        message.MessageExpiryInterval = 1;
        _ = await client.PublishAsync(message, cancellationToken);
        await clock.WaitForTimerAsync(BrokerServices.ExpiryScanInterval, cancellationToken);
        clock.Advance(BrokerServices.ExpiryScanInterval);
        _ = await log.WaitForAsync(static entry => entry.Message == $"The retained message of {Topic} has expired.", cancellationToken);
        await Assert.That((await scenario.Monitor.CaptureAsync(string.Empty)).RetainedMessages.Total).IsEqualTo(0);
    }

    /// <summary>Checks that the monitor of a stopped broker shows no clients and keeps the problems.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task StoppedBrokerIsEmptyAsync(CancellationToken cancellationToken)
    {
        using var server = new MqttServerFactory().CreateMqttServer(new MqttServerOptionsBuilder().Build());
        using var monitor = new BrokerMonitor(server, TimeProvider.System);
        var snapshot = await monitor.CaptureAsync(string.Empty).WaitAsync(cancellationToken);
        await Assert.That(snapshot.Clients.Total + snapshot.Sessions.Total + snapshot.RetainedMessages.Total).IsEqualTo(0);
        await Assert.That((await monitor.ReadStatisticsAsync()).Traffic).IsEqualTo(default(BrokerTraffic));
    }

    /// <summary>Starts a broker with the system clock.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The running broker.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<BrokerScenario> StartAsync(BrokerSettings settings, CancellationToken cancellationToken) =>
        BrokerScenario.StartAsync(settings, TimeProvider.System, cancellationToken);

    /// <summary>Creates an acknowledged message.</summary>
    /// <param name="payload">The payload.</param>
    /// <param name="retain">Whether the broker keeps the message.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage CreateMessage(string payload, bool retain) => new MqttApplicationMessageBuilder()
        .WithTopic(Topic)
        .WithPayload(payload)
        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
        .WithRetainFlag(retain)
        .Build();
}
