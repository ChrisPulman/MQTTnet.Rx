// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Formatter;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Security;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies how the workspace connects, subscribes and controls the embedded broker.</summary>
public sealed class WorkspaceConnectionTests
{
    /// <summary>The first tile topic.</summary>
    private const string First = "plant/first";

    /// <summary>The second tile topic.</summary>
    private const string Second = "plant/second";

    /// <summary>The delay before the next attempt.</summary>
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(4);

    /// <summary>The calls that start and stop the broker.</summary>
    private static readonly string[] BrokerCalls = ["StartBroker 2883", "StopBroker"];

    /// <summary>The subscriptions sent after connecting.</summary>
    private static readonly string[] SubscribeCalls = ["Subscribe #", $"Subscribe {First}", $"Subscribe {Second}"];

    /// <summary>Checks that refused subscriptions do not hide the connection and do not prevent the others.</summary>
    /// <param name="refused">The refused filters, separated by spaces.</param>
    /// <param name="status">The expected status.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("", "Connect complete")]
    [Arguments("#", "Connected, 1 subscription failed")]
    [Arguments("# plant/first", "Connected, 2 subscriptions failed")]
    public async Task RefusedSubscriptionsAreCountedAsync(string refused, string status)
    {
        await using var host = new ToolkitModelHost();
        await AddTileAsync(host, First);
        await AddTileAsync(host, Second);
        var filters = refused.Split(' ');
        host.Session.OnCall = (call, _) => call.StartsWith("Subscribe ", StringComparison.Ordinal) && Array.IndexOf(filters, call["Subscribe ".Length..]) >= 0
            ? Task.FromException(new InvalidOperationException($"{call} failed"))
            : Task.CompletedTask;
        await host.Model.ConnectCommand.Execute().FirstAsync();
        await Assert.That(host.Model.IsConnected).IsTrue();
        await Assert.That(host.Model.Status).IsEqualTo(status);
        await Assert.That(host.Session.Calls.Items[^SubscribeCalls.Length..]).IsEquivalentTo(SubscribeCalls);
    }

    /// <summary>Checks that tiles can change while the subscriptions are sent.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TilesCanChangeWhileConnectingAsync()
    {
        await using var host = new ToolkitModelHost();
        await AddTileAsync(host, First);
        await AddTileAsync(host, Second);
        host.Model.Connection.SubscribeOnConnect = false;
        host.Session.OnCall = async (call, cancellationToken) =>
        {
            if (call == $"Subscribe {First}")
            {
                _ = await host.Model.DashboardTiles[0].RemoveTileCommand.Execute().FirstAsync(cancellationToken);
            }
        };
        await host.Model.ConnectCommand.Execute().FirstAsync();
        await Assert.That(host.Model.Status).IsEqualTo("Connect complete");
        await Assert.That(host.Model.DashboardTiles).Count().IsEqualTo(1);
        await Assert.That(host.Session.Calls.Last).IsEqualTo($"Subscribe {Second}");
    }

    /// <summary>Checks that a broker that cannot start ends the connection attempt and releases the certificates.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BrokerFailureEndsConnectAsync()
    {
        await using var host = new ToolkitModelHost();
        host.Model.Connection.StartEmbeddedServer = true;
        host.Session.OnCall = static (_, _) => Task.FromException(new InvalidOperationException("port in use"));
        await host.Model.ConnectCommand.Execute().FirstAsync();
        await Assert.That(host.Model.Status).IsEqualTo("Connect failed");
        await Assert.That(host.FindLog("Connect")[0]).IsEqualTo("port in use");
        await Assert.That(host.Session.Requests.Items).IsEmpty();
    }

    /// <summary>Checks that options without effect are named before connecting.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OptionsWithoutEffectAreLoggedAsync()
    {
        await using var host = new ToolkitModelHost();
        host.Model.Connection.ProtocolVersion = MqttProtocolVersion.V311;
        host.Model.Connection.RequestResponseInformation = true;
        await host.Model.ConnectCommand.Execute().FirstAsync();
        await Assert.That(host.FindLog("Connect")[0]).EndsWith("transport: response information.");
        await Assert.That(host.Session.Requests.Last.Resources).IsTypeOf<CertificateSet>();
    }

    /// <summary>Checks that the broker can be controlled without a connection.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BrokerCommandsDoNotConnectAsync()
    {
        const int port = 2883;
        await using var host = new ToolkitModelHost();
        host.Model.Connection.EmbeddedServerPort = port;
        await host.Model.StartBrokerCommand.Execute().FirstAsync();
        await Assert.That(host.Model.IsBrokerRunning).IsTrue();
        await Assert.That(host.Model.Status).IsEqualTo("Start broker complete");
        await host.Model.StopBrokerCommand.Execute().FirstAsync();
        await Assert.That(host.Model.IsBrokerRunning).IsFalse();
        await Assert.That(host.Session.Calls.Items).IsEquivalentTo(BrokerCalls);
    }

    /// <summary>Checks that a failed disconnect still stops the broker.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisconnectStopsBrokerAfterFailureAsync()
    {
        await using var host = new ToolkitModelHost();
        host.Session.OnCall = static (call, _) => call == "Disconnect" ? Task.FromException(new IOException("Broken pipe")) : Task.CompletedTask;
        await host.Model.DisconnectCommand.Execute().FirstAsync();
        await Assert.That(host.Model.Status).IsEqualTo("Disconnect failed");
        await Assert.That(host.Session.Calls.Last).IsEqualTo("StopBroker");
    }

    /// <summary>Checks the status shown while a lost connection is restored.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ReconnectProgressIsShownAsync()
    {
        const int attempt = 3;
        await using var host = new ToolkitModelHost();
        host.Session.Outputs.ReportConnection(ConnectionState.Connecting, "Requested", null, 0);
        await Assert.That(host.Model.Status).IsEqualTo("Connecting");
        host.Session.Outputs.Connection.OnNext(new(DateTimeOffset.UnixEpoch, ConnectionState.Reconnecting, "RetryScheduled", null, attempt) { RetryDelay = RetryDelay });
        await Assert.That(host.Model.Status).IsEqualTo("Reconnecting in 4 s, attempt 3");
        await Assert.That(host.Model.IsConnected).IsFalse();
    }

    /// <summary>Checks that the subscription rows show the state and the number of messages.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SubscriptionRowsCountMessagesAsync()
    {
        await using var host = new ToolkitModelHost();
        await host.Model.SubscribeCommand.Execute().FirstAsync();
        var row = host.Model.SubscriptionList.Rows[0];
        await Assert.That(row.TopicFilter).IsEqualTo("#");
        host.Session.Subscriptions.CountMessage(First);
        host.Session.Outputs.ReportMessage(CreateMessage(host, First, MessageOrigin.Broker));
        await Assert.That(row.MatchedMessages).IsEqualTo(0L);
        host.Session.Outputs.ReportMessage(CreateMessage(host, First, MessageOrigin.Client));
        await Assert.That(row.MatchedMessages).IsEqualTo(1L);
        await row.RemoveCommand.Execute().FirstAsync();
        await Assert.That(host.Model.SubscriptionList.Rows).IsEmpty();
    }

    /// <summary>Adds a dashboard tile.</summary>
    /// <param name="host">The view model and its session.</param>
    /// <param name="topic">The topic.</param>
    /// <returns>The asynchronous command.</returns>
    private static async Task AddTileAsync(ToolkitModelHost host, string topic)
    {
        host.Model.Publisher.Topic = topic;
        await host.Model.AddSelectedTopicDashboardTileCommand.Execute().FirstAsync();
    }

    /// <summary>Creates an observed message.</summary>
    /// <param name="host">The view model and its session.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="origin">The place where the message was observed.</param>
    /// <returns>The message.</returns>
    private static ObservedMessage CreateMessage(ToolkitModelHost host, string topic, MessageOrigin origin) =>
        new(host.Session.Outputs.Snapshot(new MqttApplicationMessageBuilder().WithTopic(topic).Build(), "Test"), origin, null, null);
}
