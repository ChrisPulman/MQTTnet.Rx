// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the automatic reconnect of a session and the subscriptions it restores.</summary>
public sealed class SessionReconnectTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The topic filter used by the tests.</summary>
    private const string Filter = "plant/#";

    /// <summary>The topic filter refused by a test broker.</summary>
    private const string RefusedFilter = "secret/#";

    /// <summary>The highest number of attempts allowed by the test policy.</summary>
    private const int MaximumAttempts = 2;

    /// <summary>The delay before the first attempt.</summary>
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);

    /// <summary>The delay before the second attempt.</summary>
    private static readonly TimeSpan SecondDelay = TimeSpan.FromSeconds(2);

    /// <summary>The longest delay of the test policy.</summary>
    private static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(30);

    /// <summary>Checks that a lost connection and its subscriptions are restored.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task LostConnectionIsRestoredWithSubscriptionsAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var session = new MqttToolkitSessionService(clock);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        using var messages = new Recording<ObservedMessage>(session.Messages);
        await session.ConnectAsync(CreateRequest(broker.CreateOptions()), cancellationToken);
        var entry = await session.SubscribeAsync(CreateSubscription(Filter), cancellationToken);
        await Assert.That(entry.State).IsEqualTo(SubscriptionState.Active);

        await broker.Server.DisconnectClientAsync(LoopbackBroker.ClientId, MqttDisconnectReasonCode.AdministrativeAction);
        var scheduled = await changes.WaitForAsync(static change => change.State == ConnectionState.Reconnecting, cancellationToken);
        await Assert.That(scheduled.RetryDelay).IsEqualTo(FirstDelay);
        await Assert.That(entry.State).IsEqualTo(SubscriptionState.Suspended);

        using var lists = new Recording<IReadOnlyList<SubscriptionEntry>>(session.Subscriptions.Changes);
        await clock.WaitForTimerAsync(FirstDelay, cancellationToken);
        clock.Advance(FirstDelay);
        var restored = await changes.WaitForAsync(static change => change is { State: ConnectionState.Connected, Attempt: 1 }, cancellationToken);
        await Assert.That(restored.Reason).IsEqualTo("Success");
        _ = await lists.WaitForAsync(static list => list[0].State == SubscriptionState.Active, cancellationToken);
        await broker.Server.InjectApplicationMessage(
            new(new MqttApplicationMessageBuilder().WithTopic("plant/value").Build()),
            cancellationToken);
        var message = await messages.WaitForAsync(static message => message.Origin == MessageOrigin.Client, cancellationToken);
        await Assert.That(message.Message.Topic).IsEqualTo("plant/value");
        await Assert.That(session.Subscriptions.Entries[0].MatchedMessages).IsEqualTo(1L);
    }

    /// <summary>Checks that a broker session that survived the interruption needs no new SUBSCRIBE.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task PersistentSessionKeepsSubscriptionsAsync(CancellationToken cancellationToken)
    {
        const uint expiry = 600;
        var requested = 0;
        var clock = new ManualTimeProvider();
        await using var broker = await LoopbackBroker.StartAsync(server => server.InterceptingSubscriptionAsync += args =>
        {
            _ = Interlocked.Increment(ref requested);
            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService(clock);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        var options = broker.CreateOptions().WithCleanStart(false).WithSessionExpiryInterval(expiry);
        await session.ConnectAsync(CreateRequest(options), cancellationToken);
        _ = await session.SubscribeAsync(CreateSubscription(Filter), cancellationToken);
        await broker.Server.DisconnectClientAsync(LoopbackBroker.ClientId, MqttDisconnectReasonCode.AdministrativeAction);
        _ = await changes.WaitForAsync(static change => change.State == ConnectionState.Reconnecting, cancellationToken);
        using var lists = new Recording<IReadOnlyList<SubscriptionEntry>>(session.Subscriptions.Changes);
        await clock.WaitForTimerAsync(FirstDelay, cancellationToken);
        clock.Advance(FirstDelay);
        _ = await lists.WaitForAsync(static list => list[0].State == SubscriptionState.Active, cancellationToken);
        await Assert.That(session.LastConnect!.Result.IsSessionPresent).IsTrue();
        await Assert.That(Volatile.Read(ref requested)).IsEqualTo(1);
    }

    /// <summary>Checks that a filter refused after a reconnect is reported and does not prevent the others.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RefusedFilterDoesNotStopRestorationAsync(CancellationToken cancellationToken)
    {
        var refuse = false;
        var clock = new ManualTimeProvider();
        await using var broker = await LoopbackBroker.StartAsync(server => server.InterceptingSubscriptionAsync += args =>
        {
            if (Volatile.Read(ref refuse) && args.TopicFilter.Topic == RefusedFilter)
            {
                args.Response.ReasonCode = MqttSubscribeReasonCode.NotAuthorized;
            }

            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService(clock);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        using var log = new Recording<MqttLogEntry>(session.Log);
        await session.ConnectAsync(CreateRequest(broker.CreateOptions()), cancellationToken);
        _ = await session.SubscribeAsync(CreateSubscription(RefusedFilter), cancellationToken);
        _ = await session.SubscribeAsync(CreateSubscription(Filter), cancellationToken);
        Volatile.Write(ref refuse, true);
        await broker.Server.DisconnectClientAsync(LoopbackBroker.ClientId, MqttDisconnectReasonCode.AdministrativeAction);
        _ = await changes.WaitForAsync(static change => change.State == ConnectionState.Reconnecting, cancellationToken);
        using var lists = new Recording<IReadOnlyList<SubscriptionEntry>>(session.Subscriptions.Changes);
        await clock.WaitForTimerAsync(FirstDelay, cancellationToken);
        clock.Advance(FirstDelay);
        var list = await lists.WaitForAsync(static list => list[1].State == SubscriptionState.Active, cancellationToken);
        await Assert.That(list[0].State).IsEqualTo(SubscriptionState.Refused);
        await Assert.That(log.Contains(static entry => entry is { Level: ToolkitLogLevel.Error, Source: "Subscribe" }
            && entry.Message.Contains(RefusedFilter, StringComparison.Ordinal))).IsTrue();
    }

    /// <summary>Checks that attempts follow the policy and stop at its limit.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task AttemptsStopAtPolicyLimitAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        await using var session = new MqttToolkitSessionService(clock);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        using var log = new Recording<MqttLogEntry>(session.Log);
        await using (var broker = await LoopbackBroker.StartAsync(static _ => { }))
        {
            await session.ConnectAsync(CreateRequest(broker.CreateOptions()), cancellationToken);
        }

        await clock.WaitForTimerAsync(FirstDelay, cancellationToken);
        clock.Advance(FirstDelay);
        var second = await changes.WaitForAsync(
            static change => change is { State: ConnectionState.Reconnecting, Attempt: MaximumAttempts },
            cancellationToken);
        await Assert.That(second.RetryDelay).IsEqualTo(SecondDelay);
        await clock.WaitForTimerAsync(SecondDelay, cancellationToken);
        clock.Advance(SecondDelay);
        var last = await changes.WaitForAsync(static change => change.Reason == "ReconnectStopped", cancellationToken);
        await Assert.That(last.State).IsEqualTo(ConnectionState.Disconnected);
        await Assert.That(last.Attempt).IsEqualTo(MaximumAttempts);
        await Assert.That(log.Contains(static entry => entry.Level == ToolkitLogLevel.Error
            && entry.Message == "Automatic reconnect stopped after 2 attempts.")).IsTrue();
        await Assert.That(log.Contains(static entry => entry.Detail is not null
            && entry.Message.StartsWith("Reconnect attempt 1 failed:", StringComparison.Ordinal))).IsTrue();
    }

    /// <summary>Checks that a permanent refusal ends the attempts.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task PermanentRefusalStopsReconnectAsync(CancellationToken cancellationToken)
    {
        var refuse = false;
        var clock = new ManualTimeProvider();
        await using var broker = await LoopbackBroker.StartAsync(server => server.ValidatingConnectionAsync += args =>
        {
            args.ReasonCode = Volatile.Read(ref refuse) ? MqttConnectReasonCode.NotAuthorized : MqttConnectReasonCode.Success;
            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService(clock);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        using var log = new Recording<MqttLogEntry>(session.Log);
        await session.ConnectAsync(CreateRequest(broker.CreateOptions()), cancellationToken);
        Volatile.Write(ref refuse, true);
        await broker.Server.DisconnectClientAsync(LoopbackBroker.ClientId, MqttDisconnectReasonCode.AdministrativeAction);
        await clock.WaitForTimerAsync(FirstDelay, cancellationToken);
        clock.Advance(FirstDelay);
        var last = await changes.WaitForAsync(static change => change.Reason == "ReconnectStopped", cancellationToken);
        await Assert.That(last.Attempt).IsEqualTo(1);
        var failure = await log.WaitForAsync(static entry => entry.Message.StartsWith("Reconnect attempt 1", StringComparison.Ordinal), cancellationToken);
        await Assert.That(failure.Message).StartsWith("Reconnect attempt 1 failed: NotAuthorized");
    }

    /// <summary>Checks that a client replaced by another one with the same identifier does not fight for the session.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task TakenOverSessionIsNotReconnectedAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var first = new MqttToolkitSessionService(new ManualTimeProvider());
        await using var second = new MqttToolkitSessionService();
        using var changes = new Recording<ConnectionEvent>(first.Connection);
        using var log = new Recording<MqttLogEntry>(first.Log);
        await first.ConnectAsync(CreateRequest(broker.CreateOptions()), cancellationToken);
        await second.ConnectAsync(broker.CreateOptions().Build(), cancellationToken);
        _ = await log.WaitForAsync(
            static entry => entry.Message.StartsWith("Automatic reconnect stopped, because another client", StringComparison.Ordinal),
            cancellationToken);
        await Assert.That(changes.Contains(static change => change.State == ConnectionState.Reconnecting)).IsFalse();
        await Assert.That(changes.Last.Reason).IsEqualTo("SessionTakenOver");
    }

    /// <summary>Checks that a disconnect ends a scheduled reconnect.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task DisconnectCancelsScheduledReconnectAsync(CancellationToken cancellationToken)
    {
        var clock = new ManualTimeProvider();
        var accepted = 0;
        await using var broker = await LoopbackBroker.StartAsync(server => server.ClientConnectedAsync += args =>
        {
            _ = Interlocked.Add(ref accepted, args.ClientId == LoopbackBroker.ClientId ? 1 : 0);
            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService(clock);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        await session.ConnectAsync(CreateRequest(broker.CreateOptions()), cancellationToken);
        await broker.Server.DisconnectClientAsync(LoopbackBroker.ClientId, MqttDisconnectReasonCode.AdministrativeAction);
        await clock.WaitForTimerAsync(FirstDelay, cancellationToken);
        await session.DisconnectAsync(cancellationToken);
        clock.Advance(LongestDelay);
        await Assert.That(changes.Last.State).IsEqualTo(ConnectionState.Disconnected);
        await Assert.That(changes.Last.Reason).IsEqualTo("NormalDisconnection");
        await Assert.That(Volatile.Read(ref accepted)).IsEqualTo(1);
    }

    /// <summary>Checks that a disconnect ends a running reconnect attempt and a running restoration.</summary>
    /// <param name="blockSubscribe">Whether the broker blocks the SUBSCRIBE instead of the CONNECT.</param>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    [Arguments(false)]
    [Arguments(true)]
    public async Task DisconnectCancelsRunningReconnectAsync(bool blockSubscribe, CancellationToken cancellationToken)
    {
        var block = false;
        var blocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var clock = new ManualTimeProvider();
        await using var broker = await LoopbackBroker.StartAsync(server => server.InterceptingInboundPacketAsync += args =>
        {
            if (!Volatile.Read(ref block) || !blockSubscribe || args.Packet is not MqttSubscribePacket)
            {
                return Task.CompletedTask;
            }

            _ = blocked.TrySetResult();
            return release.Task;
        });
        broker.Server.ValidatingConnectionAsync += args =>
        {
            if (!Volatile.Read(ref block) || blockSubscribe)
            {
                return Task.CompletedTask;
            }

            _ = blocked.TrySetResult();
            return release.Task;
        };

        await using var session = new MqttToolkitSessionService(clock);
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        await session.ConnectAsync(CreateRequest(broker.CreateOptions()), cancellationToken);
        _ = await session.SubscribeAsync(CreateSubscription(Filter), cancellationToken);
        Volatile.Write(ref block, true);
        await broker.Server.DisconnectClientAsync(LoopbackBroker.ClientId, MqttDisconnectReasonCode.AdministrativeAction);
        await clock.WaitForTimerAsync(FirstDelay, cancellationToken);
        clock.Advance(FirstDelay);
        await blocked.Task.WaitAsync(cancellationToken);
        await session.DisconnectAsync(cancellationToken);
        release.SetResult();
        await Assert.That(changes.Last.Reason).IsEqualTo("NormalDisconnection");
        await Assert.That(session.Subscriptions.Entries).IsEmpty();
    }

    /// <summary>Creates a subscription request.</summary>
    /// <param name="filter">The topic filter.</param>
    /// <returns>The request.</returns>
    private static SubscriptionRequest CreateSubscription(string filter) => new(filter, MqttQualityOfServiceLevel.AtLeastOnce);

    /// <summary>Creates a request with a policy that waits exactly the expected time.</summary>
    /// <param name="options">The client options.</param>
    /// <returns>The request.</returns>
    private static ConnectRequest CreateRequest(MqttClientOptionsBuilder options) =>
        new(options.Build(), MqttReconnectPolicy.Exponential(FirstDelay, LongestDelay, MaximumAttempts) with { JitterFactor = 0 });
}
