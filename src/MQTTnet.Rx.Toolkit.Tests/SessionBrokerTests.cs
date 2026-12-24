// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the embedded broker of a session.</summary>
public sealed class SessionBrokerTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The user name of the publishing client.</summary>
    private const string UserName = "operator";

    /// <summary>Checks that the broker runs without a client and announces its start and stop.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task BrokerRunsWithoutClientAsync(CancellationToken cancellationToken)
    {
        await using var session = new MqttToolkitSessionService();
        using var changes = new Recording<EmbeddedBroker?>(session.BrokerChanges);
        var options = new EmbeddedBrokerOptions(LoopbackBroker.FindPort(), BrokerBindScope.Loopback, null);
        await session.StartEmbeddedServerAsync(options, cancellationToken);
        var broker = session.Broker;
        await Assert.That(broker!.Options).IsSameReferenceAs(options);
        await Assert.That(broker.Server.IsStarted).IsTrue();
        await Assert.That(changes.Last).IsSameReferenceAs(broker);

        await session.StartEmbeddedServerAsync(options with { }, cancellationToken);
        await Assert.That(session.Broker).IsSameReferenceAs(broker);

        await session.StopEmbeddedServerAsync(cancellationToken);
        await session.StopEmbeddedServerAsync(cancellationToken);
        await Assert.That(session.Broker).IsNull();
        await Assert.That(changes.Items).IsEquivalentTo(new[] { null, broker, null });
    }

    /// <summary>Checks that a changed port restarts the broker and closes the client that used it.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ChangedPortRestartsBrokerAsync(CancellationToken cancellationToken)
    {
        await using var session = new MqttToolkitSessionService();
        using var connections = new Recording<ConnectionEvent>(session.Connection);
        var first = new EmbeddedBrokerOptions(LoopbackBroker.FindPort(), BrokerBindScope.Loopback, null);
        await session.StartEmbeddedServerAsync(first, cancellationToken);
        await session.ConnectAsync(LoopbackBroker.CreateOptions(first.Port).Build(), cancellationToken);
        var second = first with { Port = LoopbackBroker.FindPort() };
        await session.StartEmbeddedServerAsync(second, cancellationToken);
        await Assert.That(session.Broker!.Options).IsEqualTo(second);
        await Assert.That(connections.Last.State).IsEqualTo(ConnectionState.Disconnected);
        await session.ConnectAsync(LoopbackBroker.CreateOptions(second.Port).Build(), cancellationToken);
        await Assert.That(connections.Last.State).IsEqualTo(ConnectionState.Connected);
    }

    /// <summary>Checks that a restart leaves a client of another broker connected.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RestartKeepsClientOfOtherBrokerAsync(CancellationToken cancellationToken)
    {
        await using var other = await LoopbackBroker.StartAsync(static _ => { });
        await using var session = new MqttToolkitSessionService();
        using var connections = new Recording<ConnectionEvent>(session.Connection);
        await session.ConnectAsync(other.CreateOptions().Build(), cancellationToken);
        var options = new EmbeddedBrokerOptions(LoopbackBroker.FindPort(), BrokerBindScope.Loopback, null);
        await session.StartEmbeddedServerAsync(options, cancellationToken);
        await session.StartEmbeddedServerAsync(options with { Port = LoopbackBroker.FindPort() }, cancellationToken);
        await Assert.That(connections.Last.State).IsEqualTo(ConnectionState.Connected);
    }

    /// <summary>Checks that the options hook configures the server.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ConfigureHookChangesServerOptionsAsync(CancellationToken cancellationToken)
    {
        const int pendingMessages = 7;
        await using var session = new MqttToolkitSessionService();
        var options = new EmbeddedBrokerOptions(
            LoopbackBroker.FindPort(),
            BrokerBindScope.AllInterfaces,
            static builder => builder.WithMaxPendingMessagesPerClient(pendingMessages));
        await session.StartEmbeddedServerAsync(options, cancellationToken);
        await Assert.That(session.Broker!.Server.ServerSessionItems).IsNotNull();
        await Assert.That(session.Broker.Options.Configure).IsNotNull();
        await session.ConnectAsync(LoopbackBroker.CreateOptions(options.Port).Build(), cancellationToken);
        await Assert.That(session.LastConnect!.Result.ResultCode).IsEqualTo(MqttClientConnectResultCode.Success);
    }

    /// <summary>Checks that an occupied port leaves no broker behind and that the next start works.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task OccupiedPortFailsAndCanBeRetriedAsync(CancellationToken cancellationToken)
    {
        await using var session = new MqttToolkitSessionService();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var options = new EmbeddedBrokerOptions(((IPEndPoint)listener.LocalEndpoint).Port, BrokerBindScope.Loopback, null);
        await Assert.That(() => session.StartEmbeddedServerAsync(options, cancellationToken)).Throws<SocketException>();
        await Assert.That(session.Broker).IsNull();
        listener.Stop();
        await session.StartEmbeddedServerAsync(options, cancellationToken);
        await Assert.That(session.Broker).IsNotNull();
    }

    /// <summary>Checks that broker messages name their publisher and that decoded packets are published.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task BrokerTrafficNamesPublisherAsync(CancellationToken cancellationToken)
    {
        await using var session = new MqttToolkitSessionService();
        using var messages = new Recording<ObservedMessage>(session.Messages);
        using var packets = new Recording<BrokerPacket>(session.BrokerPackets);
        var options = new EmbeddedBrokerOptions(LoopbackBroker.FindPort(), BrokerBindScope.Loopback, null);
        await session.StartEmbeddedServerAsync(options, cancellationToken);
        await session.ConnectAsync(LoopbackBroker.CreateOptions(options.Port).WithCredentials(UserName).Build(), cancellationToken);
        var message = new MqttApplicationMessageBuilder().WithTopic(Topic).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build();
        _ = await session.PublishAsync(message, cancellationToken);
        var observed = await messages.WaitForAsync(static item => item.Origin == MessageOrigin.Broker, cancellationToken);
        await Assert.That(observed.ClientId).IsEqualTo(LoopbackBroker.ClientId);
        await Assert.That(observed.UserName).IsEqualTo(UserName);
        await Assert.That(observed.Message.Topic).IsEqualTo(Topic);
        var publish = await packets.WaitForAsync(static packet => packet.Packet is MqttPublishPacket, cancellationToken);
        await Assert.That(publish.Direction).IsEqualTo(MqttPacketFlowDirection.Inbound);
        var acknowledgement = await packets.WaitForAsync(static packet => packet.Packet is MqttPubAckPacket, cancellationToken);
        await Assert.That(acknowledgement.Direction).IsEqualTo(MqttPacketFlowDirection.Outbound);
        await Assert.That(acknowledgement.ClientId).IsEqualTo(LoopbackBroker.ClientId);
    }

    /// <summary>Checks the IPv6 listener address of each scope.</summary>
    /// <param name="scope">The bind scope.</param>
    /// <param name="isSupported">Whether the host supports IPv6.</param>
    /// <param name="expected">The expected address.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments((int)BrokerBindScope.Loopback, true, "::1")]
    [Arguments((int)BrokerBindScope.AllInterfaces, true, "::")]
    [Arguments((int)BrokerBindScope.Loopback, false, "255.255.255.255")]
    [Arguments((int)BrokerBindScope.AllInterfaces, false, "255.255.255.255")]
    public async Task IPv6ListenerFollowsScopeAsync(int scope, bool isSupported, string expected) =>
        await Assert.That(EmbeddedBrokerHost.GetIPv6Address((BrokerBindScope)scope, isSupported)).IsEqualTo(IPAddress.Parse(expected));

    /// <summary>Checks which client options address the embedded broker.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ServesOnlyOwnLoopbackEndpointAsync(CancellationToken cancellationToken)
    {
        using var outputs = new SessionOutputs(TimeProvider.System);
        using var host = new EmbeddedBrokerHost(outputs);
        var port = LoopbackBroker.FindPort();
        await Assert.That(host.Serves(CreateOptions(IPAddress.Loopback.ToString(), port))).IsFalse();
        await host.StartAsync(new(port, BrokerBindScope.Loopback, null));
        await Assert.That(host.Serves(CreateOptions("127.0.0.1", port))).IsTrue();
        await Assert.That(host.Serves(CreateOptions("LOCALHOST", port))).IsTrue();
        await Assert.That(host.Serves(CreateOptions("127.0.0.1", port + 1))).IsFalse();
        await Assert.That(host.Serves(CreateOptions("broker.example", port))).IsFalse();
        await Assert.That(host.Serves(CreateOptions(new IPEndPoint(IPAddress.Loopback, port)))).IsTrue();
        await Assert.That(host.Serves(CreateOptions(new IPEndPoint(IPAddress.Loopback, port + 1)))).IsFalse();
        await Assert.That(host.Serves(CreateOptions(new IPEndPoint(IPAddress.Parse("192.0.2.1"), port)))).IsFalse();
        await Assert.That(host.Serves(CreateOptions(new UnixDomainSocketEndPoint("broker.sock")))).IsFalse();
        var webSocket = new MqttClientOptionsBuilder().WithWebSocketServer(builder => builder.WithUri($"ws://localhost:{port}/mqtt")).Build();
        await Assert.That(host.Serves(webSocket)).IsFalse();
        var departure = await host.WatchDepartureAsync("unknown");
        await Assert.That(departure.IsCompletedSuccessfully).IsTrue();
        await host.StopAsync(cancellationToken);
    }

    /// <summary>Creates TCP options for a host.</summary>
    /// <param name="host">The host.</param>
    /// <param name="port">The port.</param>
    /// <returns>The client options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptions CreateOptions(string host, int port) => new MqttClientOptionsBuilder().WithTcpServer(host, port).Build();

    /// <summary>Creates TCP options for an endpoint.</summary>
    /// <param name="endpoint">The endpoint.</param>
    /// <returns>The client options.</returns>
    private static MqttClientOptions CreateOptions(EndPoint endpoint) => new() { ChannelOptions = new MqttClientTcpOptions { RemoteEndpoint = endpoint } };
}
