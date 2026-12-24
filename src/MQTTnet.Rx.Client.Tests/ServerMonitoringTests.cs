// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
using ServerCreate = MQTTnet.Rx.Server.Reactive.Create;
#else
using MQTTnet.Rx.Server;
using ServerCreate = MQTTnet.Rx.Server.Create;
#endif
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the continuous views of the broker state.</summary>
public sealed class ServerMonitoringTests
{
    /// <summary>The identifier of the observed client.</summary>
    private const string ClientId = "monitored";

    /// <summary>The first subscribed topic.</summary>
    private const string FirstTopic = "first/topic";

    /// <summary>The second subscribed topic.</summary>
    private const string SecondTopic = "second/topic";

    /// <summary>The time between two statistics.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    /// <summary>Verifies that the client view follows connections and the broker state.</summary>
    /// <param name="isAsynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ClientsChanges_FollowConnectionsAsync(bool isAsynchronous)
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        var recorder = new SignalRecorder<IReadOnlyList<MqttClientStatusProperties>>();
        await using var subscription = isAsynchronous
            ? await server.ObserveClientsChanges().SubscribeAsync(recorder, CancellationToken.None)
            : new SynchronousSubscription(server.ClientsChanges().Subscribe(recorder));

        var stopped = await recorder.NextAsync();
        await server.StartAsync();
        using var client = await ServerTestSupport.ConnectAsync(port, ClientId);
        var connected = await recorder.NextAsync(static clients => clients.Count > 0);
        await client.DisconnectAsync(new(), CancellationToken.None);
        var disconnected = await recorder.NextAsync(static clients => clients.Count == 0);
        using var other = await ServerTestSupport.ConnectAsync(port, "other");
        _ = await recorder.NextAsync(static clients => clients.Count > 0);
        await server.StopAsync(new());
        var afterStop = await recorder.NextAsync(static clients => clients.Count == 0);

        await Assert.That(stopped).IsEmpty();
        await Assert.That(connected[0].Id).IsEqualTo(ClientId);
        await Assert.That(disconnected).IsEmpty();
        await Assert.That(afterStop).IsEmpty();
    }

    /// <summary>Verifies that the subscription view follows every way in which a subscription ends.</summary>
    /// <param name="isAsynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SubscriptionsChanges_FollowSessionsAsync(bool isAsynchronous)
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port, static builder => builder.WithPersistentSessions());
        var recorder = new SignalRecorder<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>>();
        await using var subscription = isAsynchronous
            ? await server.ObserveSubscriptionsChanges().SubscribeAsync(recorder, CancellationToken.None)
            : new SynchronousSubscription(server.SubscriptionsChanges().Subscribe(recorder));
        await server.StartAsync();

        var initial = await recorder.NextAsync();
        var client = await ConnectPersistentAsync(port, false);
        _ = await client.SubscribeAsync(FirstTopic);
        var first = await recorder.NextAsync();
        _ = await client.SubscribeAsync(SecondTopic);
        var second = await recorder.NextAsync();
        _ = await client.UnsubscribeAsync("unknown/topic");
        _ = await client.UnsubscribeAsync(FirstTopic);
        var unsubscribed = await recorder.NextAsync();
        await client.DisconnectAsync(new(), CancellationToken.None);
        client.Dispose();
        client = await ConnectPersistentAsync(port, false);
        _ = await client.SubscribeAsync(FirstTopic);
        var resumed = await recorder.NextAsync();
        await client.DisconnectAsync(new(), CancellationToken.None);
        client.Dispose();
        client = await ConnectPersistentAsync(port, true);
        var replaced = await recorder.NextAsync();
        _ = await client.SubscribeAsync(FirstTopic);
        _ = await recorder.NextAsync();
        await server.StopAsync(new());
        var stopped = await recorder.NextAsync();
        client.Dispose();

        await Assert.That(initial).IsEmpty();
        await Assert.That(GetTopics(first)).IsEquivalentTo([FirstTopic]);
        await Assert.That(GetTopics(second)).IsEquivalentTo([FirstTopic, SecondTopic]);
        await Assert.That(GetTopics(unsubscribed)).IsEquivalentTo([SecondTopic]);
        await Assert.That(GetTopics(resumed)).IsEquivalentTo([FirstTopic, SecondTopic]);
        await Assert.That(replaced).IsEmpty();
        await Assert.That(stopped).IsEmpty();
    }

    /// <summary>Verifies that the pre-start hook sees every subscription and that a deleted session is removed.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SubscriptionsChanges_RemoveDeletedSessionsAsync()
    {
        var port = ServerTestSupport.ReservePort();
        var recorder = new SignalRecorder<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>>();
        var options = new MqttServerLifetimeOptions { ConfigureBeforeStart = server => server.SubscriptionsChanges().Subscribe(recorder) };
        var (_, subscription) = await ServerTestSupport.StartAsync(
            ServerCreate.MqttServer(builder => builder.WithLoopbackEndpoint(port).Build(), options));
        using var lifetime = subscription;
        _ = await recorder.NextAsync();
        using var idle = await ServerTestSupport.ConnectAsync(port, "idle");
        using var client = await ServerTestSupport.ConnectAsync(port, ClientId);
        _ = await client.SubscribeAsync(FirstTopic);
        var subscribed = await recorder.NextAsync();

        await idle.DisconnectAsync(new(), CancellationToken.None);
        await client.DisconnectAsync(new(), CancellationToken.None);
        var deleted = await recorder.NextAsync();

        await Assert.That(GetTopics(subscribed)).IsEquivalentTo([FirstTopic]);
        await Assert.That(deleted).IsEmpty();
    }

    /// <summary>Verifies that a subscription stays when the broker refuses to end it.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SubscriptionsChanges_KeepRejectedUnsubscriptionsAsync()
    {
        const string ignoredTopic = "ignored/topic";
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        var recorder = new SignalRecorder<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>>();
        using var subscription = server.SubscriptionsChanges().Subscribe(recorder);
        server.InterceptingUnsubscriptionAsync += static eventArgs =>
        {
            eventArgs.ProcessUnsubscription = eventArgs.Topic != ignoredTopic;
            eventArgs.Response.ReasonCode = eventArgs.Topic == FirstTopic
                ? MqttUnsubscribeReasonCode.NotAuthorized
                : MqttUnsubscribeReasonCode.Success;
            return Task.CompletedTask;
        };
        await server.StartAsync();
        using var client = await ServerTestSupport.ConnectAsync(port, ClientId);
        foreach (var topic in (string[])[FirstTopic, ignoredTopic, SecondTopic])
        {
            _ = await client.SubscribeAsync(topic);
            _ = await recorder.NextAsync(value => value.ContainsKey(ClientId) && GetTopics(value).Contains(topic));
        }

        _ = await client.UnsubscribeAsync(FirstTopic);
        _ = await client.UnsubscribeAsync(ignoredTopic);
        _ = await client.UnsubscribeAsync(SecondTopic);
        var remaining = await recorder.NextAsync(static value => !GetTopics(value).Contains(SecondTopic));

        await Assert.That(GetTopics(remaining)).IsEquivalentTo([FirstTopic, ignoredTopic]);
    }

    /// <summary>Verifies that changes during a slow observer are combined into one value.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SubscriptionsChanges_CombineChangesForSlowObserverAsync()
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        await server.StartAsync();
        var recorder = new SignalRecorder<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var subscription = await server.ObserveSubscriptionsChanges().SubscribeAsync(
            async (value, cancellationToken) =>
            {
                await recorder.OnNextAsync(value, cancellationToken);
                await release.Task.WaitAsync(cancellationToken);
            },
            CancellationToken.None);
        var initial = await recorder.NextAsync();
        using var client = await ServerTestSupport.ConnectAsync(port, ClientId);
        _ = await client.SubscribeAsync(FirstTopic);
        _ = await client.SubscribeAsync(SecondTopic);
        release.SetResult();
        var combined = await recorder.NextAsync();

        await Assert.That(initial).IsEmpty();
        await Assert.That(GetTopics(combined)).IsEquivalentTo([FirstTopic, SecondTopic]);
    }

    /// <summary>Verifies that late events of a replaced session do not change the current session.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SubscriptionIndex_IgnoresReplacedSessionAsync()
    {
        var index = new SubscriptionIndex();
        var previous = new Hashtable();
        var current = new Hashtable();
        var filter = new MqttTopicFilter { Topic = FirstTopic };

        await Assert.That(index.Subscribe(ClientId, previous, filter)).IsTrue();
        await Assert.That(index.Connect(ClientId, previous)).IsFalse();
        await Assert.That(index.Connect(ClientId, current)).IsTrue();
        await Assert.That(index.Subscribe(ClientId, current, filter)).IsTrue();
        await Assert.That(index.Subscribe(ClientId, previous, new() { Topic = SecondTopic })).IsFalse();
        await Assert.That(index.Unsubscribe(ClientId, previous, FirstTopic)).IsFalse();
        await Assert.That(index.Delete(ClientId, previous)).IsFalse();
        await Assert.That(index.Delete("unknown", previous)).IsFalse();

        await Assert.That(GetTopics(index.ToSnapshot())).IsEquivalentTo([FirstTopic]);
    }

    /// <summary>Verifies that an unsubscription counts when only its end was observed.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SubscriptionIndex_AcceptsUnsubscriptionWithoutRequestAsync()
    {
        var index = new SubscriptionIndex();
        var items = new Hashtable();
        var request = new InterceptingUnsubscriptionEventArgs(ClientId, string.Empty, items, FirstTopic, [], CancellationToken.None);

        await Assert.That(index.RequestUnsubscription(request)).IsFalse();
        await Assert.That(index.Subscribe(ClientId, items, new() { Topic = FirstTopic })).IsTrue();
        await Assert.That(index.Unsubscribe(ClientId, items, FirstTopic)).IsTrue();

        await Assert.That(index.ToSnapshot()).IsEmpty();
    }

    /// <summary>Verifies that statistics combine clients, sessions and retained messages.</summary>
    /// <param name="isAsynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Statistics_ReportBrokerLoadAsync(bool isAsynchronous)
    {
        const int payloadSize = 10_000;
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttServerStatistics>();
        var subscription = isAsynchronous
            ? await server.ObserveStatistics(Interval, timeProvider).SubscribeAsync(recorder, CancellationToken.None)
            : new SynchronousSubscription(server.Statistics(Interval, timeProvider).Subscribe(recorder));

        var stopped = await recorder.NextAsync();
        await server.StartAsync();
        using var client = await ServerTestSupport.ConnectAsync(port, ClientId);
        using var other = await ServerTestSupport.ConnectAsync(port, "other");
        _ = await client.PublishStringAsync(FirstTopic, new('1', payloadSize), MqttQualityOfServiceLevel.AtLeastOnce, true);
        timeProvider.Advance(Interval);
        var running = await recorder.NextAsync();
        await subscription.DisposeAsync();
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 0);

        await Assert.That(stopped).IsEqualTo(new(false, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        await Assert.That(running.IsStarted).IsTrue();
        await Assert.That(running.ClientCount).IsEqualTo(new[] { client, other }.Length);
        await Assert.That(running.SessionCount).IsEqualTo(running.ClientCount);
        await Assert.That(running.RetainedMessageCount).IsEqualTo(1);
        await Assert.That(running.ReceivedApplicationMessagesCount).IsEqualTo(1);
        await Assert.That(running.SentApplicationMessagesCount).IsEqualTo(0);
        await Assert.That(running.ReceivedPacketsCount).IsGreaterThan(0);
        await Assert.That(running.BytesReceived).IsGreaterThan(payloadSize);
        await Assert.That(running.BytesSent).IsBetween(1, payloadSize);
    }

    /// <summary>Verifies that the default timer emits and that impossible intervals are rejected.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Statistics_ValidateIntervalAsync()
    {
        using var server = ServerTestSupport.CreateServer();

        var synchronous = await server.Statistics(Interval).FirstAsync(ServerTestSupport.Timeout);
        var asynchronous = await server.ObserveStatistics(Interval).FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(synchronous.IsStarted).IsFalse();
        await Assert.That(asynchronous).IsEqualTo(synchronous);
        await Assert.That(() => server.Statistics(TimeSpan.Zero)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => server.ObserveStatistics(TimeSpan.Zero)).Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>Connects a client whose session outlives the connection.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="cleanStart">Whether to replace an existing session.</param>
    /// <returns>The connected client.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<IMqttClient> ConnectPersistentAsync(int port, bool cleanStart) =>
        ServerTestSupport.ConnectAsync(
            port,
            ClientId,
            builder => builder.WithCleanStart(cleanStart).WithSessionExpiryInterval(uint.MaxValue));

    /// <summary>Reads the topics of the observed client.</summary>
    /// <param name="snapshot">The subscriptions of every session.</param>
    /// <returns>The topics.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static List<string> GetTopics(IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>> snapshot) =>
        new List<MqttTopicFilter>(snapshot[ClientId]).ConvertAll(static filter => filter.Topic);

    /// <summary>Lets a test dispose both kinds of subscriptions in the same way.</summary>
    /// <param name="subscription">The synchronous subscription.</param>
    private sealed class SynchronousSubscription(IDisposable subscription) : IAsyncDisposable
    {
        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            subscription.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
