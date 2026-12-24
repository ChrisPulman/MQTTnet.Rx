// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies how a session opens, uses and closes its client connection.</summary>
public sealed class SessionConnectionTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The explanation sent by test brokers.</summary>
    private const string Explanation = "user is locked";

    /// <summary>A PINGREQ packet.</summary>
    private static readonly byte[] PingRequest = [0xC0, 0];

    /// <summary>A PINGRESP packet.</summary>
    private static readonly byte[] PingResponse = [0xD0, 0];

    /// <summary>The states of a refused connection.</summary>
    private static readonly ConnectionState[] RefusedStates = [ConnectionState.Disconnected, ConnectionState.Connecting, ConnectionState.Disconnected];

    /// <summary>The simulated duration of a ping.</summary>
    private static readonly TimeSpan PingDuration = TimeSpan.FromSeconds(3);

    /// <summary>The shutdown limit of the session.</summary>
    private static readonly TimeSpan ShutdownLimit = TimeSpan.FromSeconds(2);

    /// <summary>Checks that disposal ends the connection cleanly, so that the broker does not publish the will.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task DisposeSendsDisconnectAsync(CancellationToken cancellationToken)
    {
        var left = new TaskCompletionSource<MqttClientDisconnectType>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var broker = await LoopbackBroker.StartAsync(server => server.ClientDisconnectedAsync += args =>
        {
            _ = left.TrySetResult(args.DisconnectType);
            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService();
        await session.ConnectAsync(broker.CreateOptions().WithWillTopic("state/offline").Build(), cancellationToken);
        await session.DisposeAsync();
        await Assert.That(await left.Task.WaitAsync(cancellationToken)).IsEqualTo(MqttClientDisconnectType.Clean);
    }

    /// <summary>Checks that a broker that does not answer cannot block the shutdown.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task DisposeStopsWaitingAfterShutdownLimitAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var port = LoopbackBroker.FindPort();
        await using var session = new MqttToolkitSessionService(clock);
        using var log = new Recording<MqttLogEntry>(session.Log);
        var options = new EmbeddedBrokerOptions(port, BrokerBindScope.Loopback, null)
        {
            Prepare = server => server.InterceptingInboundPacketAsync += args =>
                args.Packet is MqttDisconnectPacket ? release.Task : Task.CompletedTask,
        };
        await session.StartEmbeddedServerAsync(options, cancellationToken);
        await session.ConnectAsync(LoopbackBroker.CreateOptions(port).Build(), cancellationToken);
        var disposal = session.DisposeAsync().AsTask();
        while (!disposal.IsCompleted)
        {
            _ = await Task.WhenAny(disposal, clock.WaitForTimerAsync(ShutdownLimit, cancellationToken));
            clock.Advance(ShutdownLimit);
        }

        await disposal;
        release.SetResult();
        await Assert.That(log.Contains(static entry => entry is { Level: ToolkitLogLevel.Warning, Source: "Toolkit" }
            && entry.Message.StartsWith("The shutdown was not complete:", StringComparison.Ordinal))).IsTrue();
    }

    /// <summary>Checks that a failed DISCONNECT still ends the connection and reports it.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task DisconnectReportsStateAfterTransportFailureAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var session = new MqttToolkitSessionService();
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        using var log = new Recording<MqttLogEntry>(session.Log);
        var transport = new FaultyStreamProvider();
        await session.ConnectAsync(broker.CreateOptions().WithStreamProvider(transport).Build(), cancellationToken);
        await Assert.That(changes.Last.State).IsEqualTo(ConnectionState.Connected);
        transport.FailWrites();
        await session.DisconnectAsync(cancellationToken);
        await Assert.That(changes.Last.State).IsEqualTo(ConnectionState.Disconnected);
        await Assert.That(log.Contains(static entry => entry.Level == ToolkitLogLevel.Warning
            && entry.Message.StartsWith("The connection ended without a clean disconnect:", StringComparison.Ordinal)
            && entry.Detail is not null)).IsTrue();
        await Assert.That(() => session.PingAsync(cancellationToken)).Throws<InvalidOperationException>();
    }

    /// <summary>Checks that the configured timeout limits a connection attempt and is named in the failure.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ConnectUsesConfiguredTimeoutAsync(CancellationToken cancellationToken)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var clock = new ManualTimeProvider();
        await using var session = new MqttToolkitSessionService(clock);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        var limit = TimeSpan.FromSeconds(1);
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var attempt = session.ConnectAsync(LoopbackBroker.CreateOptions(port).WithTimeout(limit).Build(), cancellationToken);
        using var accepted = await listener.AcceptTcpClientAsync(cancellationToken);
        await clock.WaitForTimerAsync(limit, cancellationToken);
        clock.Advance(limit);
        var failure = await Assert.That(async () => await attempt).Throws<TimeoutException>();
        await Assert.That(failure!.Message).IsEqualTo("Connect timed out after 1 s without an answer from the broker.");
        await Assert.That(changes.Last.State).IsEqualTo(ConnectionState.Disconnected);
        await Assert.That(changes.Last.Error).IsSameReferenceAs(failure);
        await Assert.That(session.LastConnect).IsNull();
    }

    /// <summary>Checks that a refused connection explains the broker's reason and keeps the answer.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RefusedConnectionShowsBrokerReasonAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static server => server.ValidatingConnectionAsync += static args =>
        {
            args.ReasonCode = MqttConnectReasonCode.NotAuthorized;
            args.ReasonString = Explanation;
            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService();
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        var options = broker.CreateOptions().Build();
        var failure = await Assert.That(() => session.ConnectAsync(options, cancellationToken)).Throws<InvalidOperationException>();
        await Assert.That(failure!.Message).Contains("NotAuthorized").And.Contains(Explanation);
        await Assert.That(failure.InnerException).IsTypeOf<MqttClientConnectRejectedException>();
        await Assert.That(Array.ConvertAll(changes.Items, static change => change.State)).IsEquivalentTo(RefusedStates);
        await Assert.That(changes.Last.ReasonString).IsEqualTo(Explanation);
        await Assert.That(session.LastConnect!.Options).IsSameReferenceAs(options);
        await Assert.That(session.LastConnect.Result.ResultCode).IsEqualTo(MqttClientConnectResultCode.NotAuthorized);
    }

    /// <summary>Checks that a refused publish is a failure that explains the broker's reason.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RefusedPublishFailsWithBrokerReasonAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static server => server.InterceptingPublishAsync += static args =>
        {
            args.Response.ReasonCode = MqttPubAckReasonCode.NotAuthorized;
            args.Response.ReasonString = Explanation;
            args.ProcessPublish = false;
            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService();
        await session.ConnectAsync(broker.CreateOptions().Build(), cancellationToken);
        var failure = await Assert.That(() => session.PublishAsync(CreateMessage(), cancellationToken)).Throws<InvalidOperationException>();
        await Assert.That(failure!.Message).Contains(Topic).And.Contains("NotAuthorized").And.Contains(Explanation);
    }

    /// <summary>Checks that a publish without subscribers succeeds with a warning.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task PublishWithoutSubscribersWarnsAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static server => server.InterceptingPublishAsync += static args =>
        {
            args.Response.ReasonCode = MqttPubAckReasonCode.NoMatchingSubscribers;
            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService();
        using var log = new Recording<MqttLogEntry>(session.Log);
        await session.ConnectAsync(broker.CreateOptions().Build(), cancellationToken);
        var result = await session.PublishAsync(CreateMessage(), cancellationToken);
        await Assert.That(result.ReasonCode).IsEqualTo(MqttClientPublishReasonCode.NoMatchingSubscribers);
        await Assert.That((await log.WaitForAsync(static entry => entry.Source == "Publish", cancellationToken)).Level).IsEqualTo(ToolkitLogLevel.Warning);
    }

    /// <summary>Checks that a ping measures the round trip with the session clock.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task PingMeasuresRoundTripAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        await using var broker = await LoopbackBroker.StartAsync(server => server.InterceptingInboundPacketAsync += args =>
        {
            if (args.Packet is MqttPingReqPacket)
            {
                clock.Advance(PingDuration);
            }

            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService(clock);
        await session.ConnectAsync(broker.CreateOptions().Build(), cancellationToken);
        await Assert.That(await session.PingAsync(cancellationToken)).IsEqualTo(PingDuration);
    }

    /// <summary>Checks that the broker's explanation of a lost connection reaches the log and the connection events.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task LostConnectionShowsBrokerReasonAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var session = new MqttToolkitSessionService();
        using var log = new Recording<MqttLogEntry>(session.Log);
        await session.ConnectAsync(broker.CreateOptions().Build(), cancellationToken);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        await broker.Server.DisconnectClientAsync(LoopbackBroker.ClientId, new() { ReasonCode = MqttDisconnectReasonCode.AdministrativeAction, ReasonString = Explanation });
        var change = await changes.WaitForAsync(static change => change.State == ConnectionState.Disconnected, cancellationToken);
        await Assert.That(change.Reason).IsEqualTo("AdministrativeAction");
        await Assert.That(change.ReasonString).IsEqualTo(Explanation);
        var entry = await log.WaitForAsync(static entry => entry.Message.Contains(Explanation, StringComparison.Ordinal), cancellationToken);
        await Assert.That(entry.Level).IsEqualTo(ToolkitLogLevel.Warning);
    }

    /// <summary>Checks that the raw packets of the client are published with their direction and protocol version.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ClientPacketsContainRawDataAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var session = new MqttToolkitSessionService();
        await session.ConnectAsync(broker.CreateOptions().Build(), cancellationToken);
        using var packets = new Recording<ClientPacket>(session.ClientPackets);
        _ = await session.PingAsync(cancellationToken);
        var request = await packets.WaitForAsync(static packet => packet.Direction == MqttPacketFlowDirection.Outbound, cancellationToken);
        var response = await packets.WaitForAsync(static packet => packet.Direction == MqttPacketFlowDirection.Inbound, cancellationToken);
        await Assert.That(request.Data).IsEquivalentTo(PingRequest);
        await Assert.That(response.Data).IsEquivalentTo(PingResponse);
        await Assert.That(request.ProtocolVersion).IsEqualTo(MqttProtocolVersion.V500);
    }

    /// <summary>Checks that the session uses the identifier assigned by the broker.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task AssignedClientIdentifierIsUsedForCleanDepartureAsync(CancellationToken cancellationToken)
    {
        const string assigned = "assigned-by-broker";
        var port = LoopbackBroker.FindPort();
        await using var session = new MqttToolkitSessionService();
        using var log = new Recording<MqttLogEntry>(session.Log);
        var options = new EmbeddedBrokerOptions(port, BrokerBindScope.Loopback, null)
        {
            Prepare = static server => server.ValidatingConnectionAsync += static args =>
            {
                args.AssignedClientIdentifier = assigned;
                return Task.CompletedTask;
            },
        };
        await session.StartEmbeddedServerAsync(options, cancellationToken);
        await session.ConnectAsync(LoopbackBroker.CreateOptions(port).WithClientId(string.Empty).Build(), cancellationToken);
        await Assert.That(session.LastConnect!.Result.AssignedClientIdentifier).IsEqualTo(assigned);
        await session.DisconnectAsync(cancellationToken);
        await Assert.That(log.Contains(static entry => entry.Message == $"Connected as {assigned}; result Success.")).IsTrue();
        await Assert.That(await session.Broker!.Server.GetClientsAsync()).IsEmpty();
    }

    /// <summary>Checks that the client uses the keep alive of the broker and that the requested one is still shown.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task KeepAliveOfTheBrokerIsUsedAsync(CancellationToken cancellationToken)
    {
        const int demanded = 7;
        var requested = TimeSpan.FromMinutes(1);
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        using var advertisement = broker.Server.AdvertiseCapabilities(new() { ServerKeepAlive = demanded });
        await using var session = new MqttToolkitSessionService();
        var options = LoopbackBroker.CreateOptions(broker.Port).WithKeepAlivePeriod(requested).Build();
        await session.ConnectAsync(options, cancellationToken);
        await Assert.That(options.KeepAlivePeriod).IsEqualTo(TimeSpan.FromSeconds(demanded));
        await Assert.That(session.LastConnect!.RequestedKeepAlive).IsEqualTo(requested);
    }

    /// <summary>Creates a message with acknowledged delivery.</summary>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage CreateMessage() => new MqttApplicationMessageBuilder()
        .WithTopic(Topic)
        .WithPayload("42")
        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
        .Build();
}
