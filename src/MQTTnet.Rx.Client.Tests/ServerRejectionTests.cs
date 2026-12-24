// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Net;
using MQTTnet.Adapter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using MQTTnet.Server;
using MQTTnet.Server.EnhancedAuthentication;
using NSubstitute;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the short answers to client requests and the configured authentication exchange.</summary>
public sealed class ServerRejectionTests
{
    /// <summary>The identifier of a rejected client.</summary>
    private const string ClientId = "client";

    /// <summary>The number of bytes in the authentication data.</summary>
    private const int AuthenticationDataLength = 4;

    /// <summary>The topic of the rejected requests.</summary>
    private const string Topic = "rejected/topic";

    /// <summary>The explanation that clients receive.</summary>
    private const string Reason = "Not allowed.";

    /// <summary>Verifies that a rejected client receives the reason.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ValidatingConnection_RejectsClientAsync()
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        await server.StartAsync();
        using var validation = server.ValidatingConnection().Subscribe(static eventArgs =>
        {
            if (eventArgs.ClientId == "short")
            {
                eventArgs.Reject(MqttConnectReasonCode.Banned);
                return;
            }

            eventArgs.Reject(MqttConnectReasonCode.NotAuthorized, Reason);
        });

        var brief = await ConnectAsync(port, "short");
        var explained = await ConnectAsync(port, "explained");

        await Assert.That(brief.ResultCode).IsEqualTo(MqttClientConnectResultCode.Banned);
        await Assert.That(brief.ReasonString).IsNull();
        await Assert.That(explained.ResultCode).IsEqualTo(MqttClientConnectResultCode.NotAuthorized);
        await Assert.That(explained.ReasonString).IsEqualTo(Reason);
    }

    /// <summary>Verifies that rejected messages, subscriptions and removals have no effect.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task InterceptedRequests_AreRejectedAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var server = broker.Server;
        var client = broker.ProbeClient;
        _ = await client.SubscribeAsync(Topic);
        using var removals = server.InterceptingUnsubscription().Subscribe(static eventArgs =>
            eventArgs.Reject(MqttUnsubscribeReasonCode.NotAuthorized));
        using var messages = server.InterceptingPublish().Subscribe(static eventArgs =>
            eventArgs.Reject(MqttPubAckReasonCode.QuotaExceeded, Reason, false));
        using var subscriptions = server.InterceptingSubscription().Subscribe(static eventArgs =>
            eventArgs.Reject(MqttSubscribeReasonCode.NotAuthorized, Reason, false));

        var removed = await client.UnsubscribeAsync(Topic);
        var published = await client.PublishStringAsync(Topic, "1", MqttQualityOfServiceLevel.AtLeastOnce, true);
        var subscribed = await client.SubscribeAsync("other/topic");

        await Assert.That(new List<MqttClientUnsubscribeResultItem>(removed.Items)[0].ResultCode)
            .IsEqualTo(MqttClientUnsubscribeResultCode.NotAuthorized);
        await Assert.That(published.ReasonCode).IsEqualTo(MqttClientPublishReasonCode.QuotaExceeded);
        await Assert.That(published.ReasonString).IsEqualTo(Reason);
        await Assert.That(await server.GetRetainedMessagesAsync()).IsEmpty();
        await Assert.That(new List<MqttClientSubscribeResultItem>(subscribed.Items)[0].ResultCode)
            .IsEqualTo(MqttClientSubscribeResultCode.NotAuthorized);
        await Assert.That(subscribed.ReasonString).IsEqualTo(Reason);
    }

    /// <summary>Verifies that a rejection can also close the connection.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task InterceptedMessage_ClosesConnectionAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var disconnected = new SignalRecorder<MqttClientDisconnectedEventArgs>();
        broker.ProbeClient.DisconnectedAsync += eventArgs =>
        {
            disconnected.OnNext(eventArgs);
            return Task.CompletedTask;
        };
        using var messages = broker.Server.InterceptingPublish().Subscribe(static eventArgs =>
            eventArgs.Reject(MqttPubAckReasonCode.NotAuthorized, Reason, true));

        _ = await broker.ProbeClient.PublishStringAsync(Topic, "1");
        _ = await disconnected.NextAsync();

        await Assert.That(broker.ProbeClient.IsConnected).IsFalse();
    }

    /// <summary>Verifies that every short form keeps its values and refuses a successful reason code.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Reject_RequiresFailureCodeAsync()
    {
        var message = new MqttApplicationMessage { Topic = Topic };
        var items = new Hashtable();
        var publish = new InterceptingPublishEventArgs(message, ClientId, "user", items, CancellationToken.None);
        var subscribe = new InterceptingSubscriptionEventArgs(ClientId, "user", null!, new(), [], CancellationToken.None);
        var unsubscribe = new InterceptingUnsubscriptionEventArgs(ClientId, "user", items, Topic, [], CancellationToken.None);

        publish.Reject(MqttPubAckReasonCode.NotAuthorized);
        subscribe.Reject(MqttSubscribeReasonCode.NotAuthorized);
        unsubscribe.Reject(MqttUnsubscribeReasonCode.NotAuthorized, Reason, true);

        await Assert.That(publish.ProcessPublish || subscribe.ProcessSubscription || unsubscribe.ProcessUnsubscription).IsFalse();
        await Assert.That(publish.CloseConnection || subscribe.CloseConnection).IsFalse();
        await Assert.That(unsubscribe.CloseConnection).IsTrue();
        await Assert.That(unsubscribe.Response.ReasonString).IsEqualTo(Reason);
        await Assert.That(() => publish.Reject(MqttPubAckReasonCode.Success)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => subscribe.Reject(MqttSubscribeReasonCode.GrantedQoS2)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => unsubscribe.Reject(MqttUnsubscribeReasonCode.Success)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(static () => CreateValidation(Substitute.For<IMqttChannelAdapter>()).Reject(MqttConnectReasonCode.Success))
            .Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>Verifies that the configured authentication data is sent.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ExchangeEnhancedAuthentication_SendsConfiguredDataAsync()
    {
        var adapter = Substitute.For<IMqttChannelAdapter>();
        _ = adapter.SendPacketAsync(Arg.Any<MqttPacket>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _ = adapter.ReceivePacketAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<MqttPacket>(new MqttAuthPacket { AuthenticationMethod = "method", ReasonString = Reason }));
        var eventArgs = CreateValidation(adapter);
        static void Configure(ExchangeEnhancedAuthenticationOptionsFactory factory) =>
            factory.WithAuthenticationData("data"u8.ToArray());

        var synchronous = await eventArgs.ExchangeEnhancedAuthentication(Configure).FirstAsync(ServerTestSupport.Timeout);
        var asynchronous = await eventArgs.ObserveExchangeEnhancedAuthentication(Configure).FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(synchronous.ReasonString).IsEqualTo(Reason);
        await Assert.That(asynchronous.ReasonString).IsEqualTo(Reason);
        await adapter.Received(1 + 1).SendPacketAsync(
            Arg.Is<MqttPacket>(static packet => ((MqttAuthPacket)packet).AuthenticationData.Length == AuthenticationDataLength),
            Arg.Any<CancellationToken>());
    }

    /// <summary>Creates the event data of a connecting client.</summary>
    /// <param name="adapter">The connection.</param>
    /// <returns>The event data.</returns>
    private static ValidatingConnectionEventArgs CreateValidation(IMqttChannelAdapter adapter) =>
        new(new() { AuthenticationMethod = "method" }, adapter, new Hashtable(), CancellationToken.None);

    /// <summary>Connects a client for a moment and reads the connection result.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <returns>The connection result.</returns>
    private static async Task<MqttClientConnectResult> ConnectAsync(int port, string clientId)
    {
        using var client = new MqttClientFactory().CreateMqttClient();
        using var cancellation = new CancellationTokenSource(ServerTestSupport.Timeout);
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(IPAddress.Loopback.ToString(), port)
            .WithClientId(clientId)
            .Build();
        return await client.ConnectAsync(options, cancellation.Token);
    }
}
