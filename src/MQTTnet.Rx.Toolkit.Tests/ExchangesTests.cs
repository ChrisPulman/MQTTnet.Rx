// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Exchanges;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the analysis of requests and answers without a window.</summary>
public sealed class ExchangesTests
{
    /// <summary>The topic of the messages.</summary>
    private const string Topic = "plant/value";

    /// <summary>The state of an exchange that the end of its connection has cut off.</summary>
    private const string Interrupted = "Interrupted";

    /// <summary>The summary without any exchange.</summary>
    private const string EmptySummary = "0 listed, 0 open.";

    /// <summary>Checks that open exchanges are updated until they end, and that the selected one keeps its details.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OpenExchangesAreUpdatedAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Exchanges;
        await Assert.That(model.Summary).IsEqualTo(EmptySummary);
        await Assert.That(model.Details).IsNull();
        Observe(host, clock, MqttPacketFlowDirection.Outbound, CreatePublish());
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(model.Summary).IsEqualTo("1 listed, 1 open.");
        model.SelectedExchange = model.Exchanges[0];
        await Assert.That(model.Details!.DurationText).IsEqualTo("1.00 s");
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(model.Details!.DurationText).IsEqualTo("2.00 s");
        await Assert.That(model.Details.Findings).IsEqualTo(ExchangeFindings.Slow);
        await Assert.That(model.SelectedExchange).IsSameReferenceAs(model.Exchanges[0]);
        Observe(host, clock, MqttPacketFlowDirection.Inbound, new MqttPubAckPacket { PacketIdentifier = 1 });
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(model.Details!.StateText).IsEqualTo("Completed");
        await Assert.That(model.Summary).IsEqualTo("1 listed, 0 open.");
        await Assert.That(model.Statistics).Count().IsEqualTo(1);
        await model.ClearCommand.Execute().FirstAsync();
        await Assert.That(model.Details).IsNull();
        await Assert.That(model.SelectedExchange).IsNull();
        await Assert.That(model.Summary).IsEqualTo(EmptySummary);
        await Assert.That(model.Statistics).IsEmpty();
    }

    /// <summary>Checks the filters and the limit for slow exchanges.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FiltersSelectExchangesAsync()
    {
        const int answerMilliseconds = 40;
        const int slowMilliseconds = 20;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Exchanges;
        Exchange(host, clock, answerMilliseconds);
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(model.Exchanges).IsEmpty();
        model.SelectedSelection = model.Selections[1];
        await Assert.That(model.Exchanges).Count().IsEqualTo(1);
        await Assert.That(model.Exchanges[0].HasFindings).IsFalse();
        model.SelectedOrigin = model.Origins[1];
        await Assert.That(model.Exchanges).IsEmpty();
        model.SelectedOrigin = null;
        model.SearchText = "nowhere";
        await Assert.That(model.Exchanges).IsEmpty();
        model.SearchText = Topic;
        await Assert.That(model.Exchanges).Count().IsEqualTo(1);
        model.SelectedSelection = null;
        model.SlowMilliseconds = slowMilliseconds;
        await Assert.That(model.Exchanges).IsEmpty();
        Exchange(host, clock, answerMilliseconds);
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(model.Exchanges[0].Findings).IsEqualTo(ExchangeFindings.Slow);
    }

    /// <summary>Checks that a lost connection and a stopped broker interrupt the open exchanges.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LostConnectionsInterruptExchangesAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Exchanges;
        await host.Session.StartEmbeddedServerAsync(new(1, BrokerBindScope.Loopback, null), CancellationToken.None);
        Observe(host, clock, MqttPacketFlowDirection.Outbound, CreatePublish());
        host.Session.Outputs.ClientPackets.OnNext(
            PacketFactory.Encode(clock.GetLocalNow(), MqttPacketFlowDirection.Outbound, Formatter.MqttProtocolVersion.V500, new MqttPingReqPacket()));
        host.Session.Outputs.ReportConnection(ConnectionState.Connected, "Success", null, 0);
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(model.Summary).IsEqualTo("2 listed, 2 open.");
        host.Session.Outputs.ReportConnection(ConnectionState.Reconnecting, "Lost", null, 1);
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(model.Exchanges[0].StateText).IsEqualTo(Interrupted);
        await Assert.That(model.Summary).IsEqualTo("2 listed, 1 open.");
        await host.Session.StopEmbeddedServerAsync(CancellationToken.None);
        host.Session.Outputs.ReportConnection(ConnectionState.Disconnected, "Lost", null, 0);
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(model.Exchanges[1].StateText).IsEqualTo(Interrupted);
        await Assert.That(model.Summary).IsEqualTo("2 listed, 0 open.");
    }

    /// <summary>Checks that the summary names the exchanges that are missing.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingExchangesAreNamedAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        for (var index = 1; index <= ExchangeTracker.MaximumOpen + 1; index++)
        {
            Observe(host, clock, MqttPacketFlowDirection.Outbound, PacketFactory.CreatePublish(Topic, MqttQualityOfServiceLevel.AtLeastOnce, (ushort)index));
        }

        Observe(host, clock, MqttPacketFlowDirection.Inbound, new MqttDisconnectPacket());
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await Assert.That(host.Model.Exchanges.Summary).IsEqualTo(
            "1,000 listed, 0 open. 9,000 older exchanges with findings were removed. 1 requests were not followed, because too many are open.");
    }

    /// <summary>Checks that the listed exchanges are exported from the oldest to the newest.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ListedExchangesAreExportedAsync()
    {
        const int second = 2;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        using var storage = new FakeStorage();
        Observe(host, clock, MqttPacketFlowDirection.Inbound, CreatePublish());
        Observe(
            host,
            clock,
            MqttPacketFlowDirection.Outbound,
            new MqttPubAckPacket { PacketIdentifier = 1, ReasonCode = MqttPubAckReasonCode.QuotaExceeded });
        Observe(host, clock, MqttPacketFlowDirection.Inbound, new MqttPingReqPacket());
        clock.Advance(ExchangesViewModel.RefreshInterval);
        await host.Model.Exchanges.ExportCommand.Execute(storage.Provider).FirstAsync();
        var lines = storage.Text.Split("\r\n");
        await Assert.That(lines[1]).Contains($"Message QoS 1,To broker,1,{Topic},QuotaExceeded,0,Refused,");
        await Assert.That(lines[1]).Contains("PUBLISH from the client (0.0 ms); PUBACK from the broker, QuotaExceeded (0.0 ms)");
        await Assert.That(lines[second]).Contains("Waiting for PINGRESP,1000,");
    }

    /// <summary>Checks a real client that receives a message and disappears without an acknowledgement.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RealClientWithoutAcknowledgementIsFoundAsync()
    {
        const int timeoutSeconds = 30;
        const string lost = "lost-client";
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        var clock = new ManualTimeProvider();
        var session = new MqttToolkitSessionService();
        await using var context = new ToolkitContext(session, clock, static action => action());
        using var model = new ExchangesViewModel(context);
        var port = LoopbackBroker.FindPort();
        await session.StartEmbeddedServerAsync(port, timeout.Token);
        var departed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var departure = session.Broker!.Server.ClientDisconnected().SubscribePrimitives(_ => departed.TrySetResult());
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new MqttClientFactory().CreateMqttClient();
        using var messages = client.ApplicationMessageReceived().SubscribePrimitives(args =>
        {
            args.AutoAcknowledge = false;
            _ = received.TrySetResult();
        });
        _ = await client.ConnectAsync(LoopbackBroker.CreateOptions(port).WithClientId(lost).Build(), timeout.Token);
        _ = await client.SubscribeAsync(Topic, MqttQualityOfServiceLevel.AtLeastOnce, timeout.Token);
        _ = await client.PublishAsync(new() { Topic = Topic, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce }, timeout.Token);
        await received.Task.WaitAsync(timeout.Token);
        client.Dispose();
        await departed.Task.WaitAsync(timeout.Token);
        clock.Advance(ExchangesViewModel.RefreshInterval);
        var exchange = model.Exchanges[^1];
        await Assert.That(exchange.StateText).IsEqualTo(Interrupted);
        await Assert.That(exchange.First.ClientId).IsEqualTo(lost);
        await Assert.That(exchange.DirectionText).IsEqualTo("To client");
        await Assert.That(exchange.Explanation).StartsWith("The connection ended before PUBACK was sent.");
        await session.StopEmbeddedServerAsync(timeout.Token);
    }

    /// <summary>Creates a message with the first packet identifier.</summary>
    /// <returns>The packet.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttPublishPacket CreatePublish() => PacketFactory.CreatePublish(Topic, MqttQualityOfServiceLevel.AtLeastOnce, 1);

    /// <summary>Lets the broker answer a message.</summary>
    /// <param name="host">The tested window model.</param>
    /// <param name="clock">The clock of the model.</param>
    /// <param name="milliseconds">The time until the answer.</param>
    private static void Exchange(ToolkitModelHost host, ManualTimeProvider clock, int milliseconds)
    {
        Observe(host, clock, MqttPacketFlowDirection.Inbound, CreatePublish());
        clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        Observe(host, clock, MqttPacketFlowDirection.Outbound, new MqttPubAckPacket { PacketIdentifier = 1 });
    }

    /// <summary>Lets the broker observe a packet.</summary>
    /// <param name="host">The tested window model.</param>
    /// <param name="clock">The clock of the model.</param>
    /// <param name="direction">The direction seen from the broker.</param>
    /// <param name="packet">The packet.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Observe(ToolkitModelHost host, ManualTimeProvider clock, MqttPacketFlowDirection direction, MqttPacket packet) =>
        host.Session.Outputs.BrokerPackets.OnNext(new(clock.GetLocalNow(), direction, PacketFactory.ClientId, packet));
}
