// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the reactive forms of the resilient operations with packet properties and of the transport.</summary>
[NotInParallel]
public sealed class ResilientClientExtensionTests
{
    /// <summary>The topic.</summary>
    private const string Topic = "extensions/topic";

    /// <summary>The number of forms of each configurable operation.</summary>
    private const int Forms = 4;

    /// <summary>The number of messages in the queue test.</summary>
    private const int QueuedMessages = 2;

    /// <summary>Subscribe and unsubscribe requests accept options and a configuration.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SubscriptionRequests_AcceptOptionsAndConfigurationsAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var subscribeOptions = new MqttClientSubscribeOptionsBuilder().WithTopicFilter("extensions/1").Build();
        var unsubscribeOptions = new MqttClientUnsubscribeOptionsBuilder().WithTopicFilter("extensions/5").Build();

        _ = await client.Subscribe(subscribeOptions).FirstAsync(Support.OperationTimeout);
        _ = await client.Subscribe(static builder => builder.WithTopicFilter("extensions/2")).FirstAsync(Support.OperationTimeout);
        _ = await client.ObserveSubscribe(new MqttClientSubscribeOptionsBuilder().WithTopicFilter("extensions/3").Build()).FirstAsync(Support.OperationTimeout);
        _ = await client.ObserveSubscribe(static builder => builder.WithTopicFilter("extensions/4")).FirstAsync(Support.OperationTimeout);
        _ = await client.Unsubscribe(unsubscribeOptions).FirstAsync(Support.OperationTimeout);
        _ = await client.Unsubscribe(static builder => builder.WithTopicFilter("extensions/6")).FirstAsync(Support.OperationTimeout);
        _ = await client.ObserveUnsubscribe(new MqttClientUnsubscribeOptionsBuilder().WithTopicFilter("extensions/7").Build()).FirstAsync(Support.OperationTimeout);
        _ = await client.ObserveUnsubscribe(static builder => builder.WithTopicFilter("extensions/8")).FirstAsync(Support.OperationTimeout);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => transport.UnsubscribeRequests.Count == 1);
        await client.StopAsync();

        await Assert.That(Support.GetSubscribedTopics(transport)).IsEqualTo("extensions/1,extensions/2,extensions/3,extensions/4");
        await Assert.That(string.Join(',', transport.UnsubscribeRequests[0].TopicFilters)).IsEqualTo("extensions/5,extensions/6,extensions/7,extensions/8");
    }

    /// <summary>A stop sends the configured DISCONNECT packet.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Stop_SendsTheConfiguredPacketAsync()
    {
        using var transport = new ScriptedMqttClient();
        var reasons = new ConcurrentQueue<string>();
        transport.DisconnectHandler = (options, _) =>
        {
            reasons.Enqueue($"{options.Reason}:{options.ReasonString}");
            return Task.CompletedTask;
        };
        using var client = Support.CreateClient(transport);
        var options = new MqttClientDisconnectOptionsBuilder().WithReason(MqttClientDisconnectOptionsReason.DisconnectWithWillMessage).Build();
        var stops = new[]
        {
            client.Stop(options),
            client.Stop(static builder => builder.WithReasonString("classic")),
            client.ObserveStop(options).ToObservable(),
            client.ObserveStop(static builder => builder.WithReasonString("asynchronous")).ToObservable(),
        };

        foreach (var stop in stops)
        {
            await client.StartAsync(Support.CreateOptions());
            await Support.WaitUntilAsync(() => client.IsConnected);
            _ = await stop.FirstAsync(Support.OperationTimeout);
        }

        await Assert.That(reasons.Count).IsEqualTo(Forms);
        await Assert.That(string.Join(',', reasons)).IsEqualTo(
            "DisconnectWithWillMessage:,NormalDisconnection:classic,DisconnectWithWillMessage:,NormalDisconnection:asynchronous");
    }

    /// <summary>Transport publications bypass the queue and return the answer of the server.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Publish_ReturnsTheAnswerOfTheServerAsync()
    {
        using var transport = new ScriptedMqttClient { PublishHandler = static (_, _) => Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.NoMatchingSubscribers)) };
        using var client = Support.CreateClient(transport);
        var message = new MqttApplicationMessage { Topic = Topic };

        MqttClientPublishResult[] results =
        [
            await client.Publish(message).FirstAsync(Support.OperationTimeout),
            await client.Publish(static builder => builder.WithTopic(Topic)).FirstAsync(Support.OperationTimeout),
            await client.ObservePublish(message).FirstAsync(Support.OperationTimeout),
            await client.ObservePublish(static builder => builder.WithTopic(Topic)).FirstAsync(Support.OperationTimeout),
        ];

        await Assert.That(Array.TrueForAll(results, static result => result.ReasonCode == MqttClientPublishReasonCode.NoMatchingSubscribers)).IsTrue();
        await Assert.That(transport.PublishedMessages.Count).IsEqualTo(Forms);
        await Assert.That(client.PendingApplicationMessagesCount).IsEqualTo(0);
    }

    /// <summary>The events and the authentication exchange of the transport are available on the resilient client.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task TransportEvents_AreForwardedAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var events = new ConcurrentQueue<string>();
        using var connecting = client.Connecting().Subscribe(_ => events.Enqueue("connecting"));
        using var observedConnecting = client.ObserveConnecting().ToObservable().Subscribe(_ => events.Enqueue("connecting"));
        using var packets = client.InspectPacket().Subscribe(_ => events.Enqueue("packet"));
        using var observedPackets = client.ObserveInspectPacket().ToObservable().Subscribe(_ => events.Enqueue("packet"));
        var data = new MqttEnhancedAuthenticationExchangeData();

        await transport.RaiseConnectionAttemptAsync();
        await Support.WaitUntilAsync(() => events.Count == Forms / QueuedMessages);
        await transport.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Inbound, []));
        await Support.WaitUntilAsync(() => events.Count == Forms);
        _ = await client.SendEnhancedAuthenticationExchangeData(data).FirstAsync(Support.OperationTimeout);
        _ = await client.ObserveSendEnhancedAuthenticationExchangeData(data).FirstAsync(Support.OperationTimeout);

        await Assert.That(string.Join(',', events)).IsEqualTo("connecting,connecting,packet,packet");
    }

    /// <summary>The queue length is reported at once and after each change.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PendingApplicationMessagesCount_IsObservableAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var classic = new ConcurrentQueue<int>();
        var asynchronous = new ConcurrentQueue<int>();
        using var classicSubscription = client.PendingApplicationMessagesCountChanges().Subscribe(classic.Enqueue);
        using var asynchronousSubscription = client.ObservePendingApplicationMessagesCount().ToObservable().Subscribe(asynchronous.Enqueue);
        var connected = Support.CreateSignal();
        transport.ConnectHandler = async (_, _) =>
        {
            await connected.Task;
            return new();
        };

        await client.StartAsync(Support.CreateOptions());
        for (var index = 0; index < QueuedMessages; index++)
        {
            await client.EnqueueAsync(Support.CreateMessage(Topic));
        }

        connected.SetResult();
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();
        await Support.WaitUntilAsync(() => asynchronous.Count == classic.Count);

        await Assert.That(string.Join(',', classic)).IsEqualTo("0,1,2,1,0");
        await Assert.That(string.Join(',', asynchronous)).IsEqualTo("0,1,2,1,0");
    }

    /// <summary>A stop reports the cleared queue.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PendingApplicationMessagesCount_ReportsAStopAsync()
    {
        using var transport = new ScriptedMqttClient { ConnectHandler = static (_, _) => Task.FromException<MqttClientConnectResult>(new InvalidOperationException("scripted outage")) };
        using var client = Support.CreateClient(transport);
        await client.StartAsync(Support.CreateOptions());
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        var counts = new ConcurrentQueue<int>();
        using (client.PendingApplicationMessagesCountChanges().Subscribe(counts.Enqueue))
        {
            await client.StopAsync();
        }

        await Assert.That(string.Join(',', counts)).IsEqualTo("1,0");
    }

    /// <summary>Interceptors are available as an asynchronous observable that can reject a message.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ObserveInterceptingPublishMessage_CanRejectAMessageAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        using var interceptor = client.ObserveInterceptingPublishMessage().ToObservable().Subscribe(static args => args.AcceptPublish = false);

        await client.StartAsync(Support.CreateOptions());
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(transport.PublishedMessages.Count).IsEqualTo(0);
    }
}
