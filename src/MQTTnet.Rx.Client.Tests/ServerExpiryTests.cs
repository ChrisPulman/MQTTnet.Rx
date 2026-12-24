// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that sessions and retained messages are removed after their expiry interval.</summary>
public sealed class ServerExpiryTests
{
    /// <summary>The topic of the first expiring message.</summary>
    private const string FirstTopic = "expiry/first";

    /// <summary>The topic of the second expiring message.</summary>
    private const string SecondTopic = "expiry/second";

    /// <summary>The topic of a message that does not expire.</summary>
    private const string PermanentTopic = "expiry/permanent";

    /// <summary>The expiry interval in seconds.</summary>
    private const uint ExpirySeconds = 60;

    /// <summary>The time that lets an interval elapse.</summary>
    private static readonly TimeSpan Expiry = TimeSpan.FromSeconds(ExpirySeconds);

    /// <summary>The time that lets half of an interval elapse.</summary>
    private static readonly TimeSpan HalfExpiry = Expiry * 0.5;

    /// <summary>The time between two scans.</summary>
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(1);

    /// <summary>Verifies that only sessions with an elapsed interval are deleted.</summary>
    /// <param name="isAsynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task EnforceExpiry_DeletesExpiredSessionsAsync(bool isAsynchronous)
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port, static builder => builder.WithPersistentSessions());
        await server.StartAsync();
        await CreateSessionAsync(port, "expiring", static builder => builder.WithSessionExpiryInterval(ExpirySeconds));
        await CreateSessionAsync(port, "endless", static builder => builder.WithSessionExpiryInterval(uint.MaxValue));
        await CreateSessionAsync(
            port,
            "legacy",
            static builder => builder.WithProtocolVersion(MqttProtocolVersion.V311).WithCleanSession(false));
        using var connected = await ServerTestSupport.ConnectAsync(
            port,
            "connected",
            static builder => builder.WithSessionExpiryInterval(ExpirySeconds));
        var clients = new SignalRecorder<IReadOnlyList<MqttClientStatusProperties>>();
        using (server.ClientsChanges().Subscribe(clients))
        {
            _ = await clients.NextAsync(static value => value.Count == 1);
        }

        var timeProvider = new ServerTimeProvider(TimeProvider.System.GetUtcNow());
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        var subscription = isAsynchronous
            ? await server.ObserveEnforceExpiry(ScanInterval, timeProvider).SubscribeAsync(recorder, CancellationToken.None)
            : null;
        using var synchronous = isAsynchronous
            ? null
            : server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);

        timeProvider.Advance(Expiry + Expiry);
        var expired = await recorder.NextAsync();

        await Assert.That(expired).IsEqualTo(new(MqttExpiryKind.Session, "expiring"));
        var sessions = new List<MqttSessionStatus>(await server.GetSessionsAsync()).ConvertAll(static session => session.Id);
        await Assert.That(sessions).IsEquivalentTo(["endless", "legacy", "connected"]);
        await (subscription?.DisposeAsync() ?? ValueTask.CompletedTask);
    }

    /// <summary>Verifies that expired messages are cleared and that publishing again restarts the interval.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_ClearsExpiredRetainedMessagesAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        await server.StartAsync();
        await InjectAsync(server, FirstTopic, ExpirySeconds);
        await InjectAsync(server, PermanentTopic, 0);
        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        await InjectAsync(server, SecondTopic, ExpirySeconds);

        timeProvider.Advance(HalfExpiry);
        await InjectAsync(server, SecondTopic, ExpirySeconds);
        await server.InjectApplicationMessage(new(CreateMessage("expiry/transient", ExpirySeconds, false)), CancellationToken.None);
        timeProvider.Advance(HalfExpiry);
        var first = await recorder.NextAsync();
        var afterFirst = await GetRetainedTopicsAsync(server);
        timeProvider.Advance(HalfExpiry);
        var second = await recorder.NextAsync();
        var afterSecond = await GetRetainedTopicsAsync(server);

        await Assert.That(first).IsEqualTo(new(MqttExpiryKind.RetainedMessage, FirstTopic));
        await Assert.That(afterFirst).IsEquivalentTo([SecondTopic, PermanentTopic]);
        await Assert.That(second).IsEqualTo(new(MqttExpiryKind.RetainedMessage, SecondTopic));
        await Assert.That(afterSecond).IsEquivalentTo([PermanentTopic]);
    }

    /// <summary>Verifies that publishing the same message again restarts its interval when a session receives it.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_RestartsIntervalOfReceivedMessageAsync()
    {
        const string ClientId = "receiver";
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        await server.StartAsync();
        using var client = await ServerTestSupport.ConnectAsync(port, ClientId);
        await server.SubscribeAsync(ClientId, new MqttTopicFilterBuilder().WithTopic(FirstTopic).Build());
        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        await InjectAsync(server, FirstTopic, ExpirySeconds);
        await InjectAsync(server, SecondTopic, ExpirySeconds);

        timeProvider.Advance(HalfExpiry);
        await InjectAsync(server, FirstTopic, ExpirySeconds);
        timeProvider.Advance(HalfExpiry);
        var expired = await recorder.NextAsync();

        await Assert.That(expired.Name).IsEqualTo(SecondTopic);
        await Assert.That(await GetRetainedTopicsAsync(server)).IsEquivalentTo([FirstTopic]);
    }

    /// <summary>Verifies that a cleared topic starts with a new interval when it is used again.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_ForgetsClearedTopicsAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        await server.StartAsync();
        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        await using var subscription = await server.ObserveEnforceExpiry(ScanInterval, timeProvider)
            .SubscribeAsync(recorder, CancellationToken.None);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        await InjectAsync(server, FirstTopic, ExpirySeconds);
        await InjectAsync(server, SecondTopic, 1);
        await server.UpdateRetainedMessageAsync(new() { Topic = FirstTopic });

        // The second topic expires in the scan that also forgets the first topic.
        timeProvider.Advance(ScanInterval);
        var expired = await recorder.NextAsync();
        await InjectAsync(server, SecondTopic, 1);
        timeProvider.Advance(ScanInterval);
        var repeated = await recorder.NextAsync();

        await Assert.That(expired.Name).IsEqualTo(SecondTopic);
        await Assert.That(repeated.Name).IsEqualTo(SecondTopic);
    }

    /// <summary>Verifies that a rejected message does not change when the retained message of its topic expires.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_IgnoresRejectedMessagesAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        await server.StartAsync();
        await InjectAsync(server, PermanentTopic, 0);
        await InjectAsync(server, FirstTopic, 1);
        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        server.InterceptingPublishAsync += static eventArgs =>
        {
            eventArgs.ProcessPublish = false;
            return Task.CompletedTask;
        };
        await InjectAsync(server, PermanentTopic, 1);

        timeProvider.Advance(ScanInterval);
        var expired = await recorder.NextAsync();

        await Assert.That(expired).IsEqualTo(new(MqttExpiryKind.RetainedMessage, FirstTopic));
        await Assert.That(await GetRetainedTopicsAsync(server)).IsEquivalentTo([PermanentTopic]);
    }

    /// <summary>Verifies that a message set through the server API starts its own interval.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_FollowsMessagesSetThroughServerAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        await server.StartAsync();
        await InjectAsync(server, FirstTopic, 1);
        await InjectAsync(server, PermanentTopic, 0);
        await InjectAsync(server, SecondTopic, 1);
        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        await server.UpdateRetainedMessageAsync(CreateMessage(FirstTopic, ExpirySeconds, true, "2"));
        await server.UpdateRetainedMessageAsync(CreateMessage(PermanentTopic, ExpirySeconds, true, "2"));

        timeProvider.Advance(ScanInterval);
        var first = await recorder.NextAsync();
        var afterFirst = await GetRetainedTopicsAsync(server);
        timeProvider.Advance(Expiry);
        string[] expired = [(await recorder.NextAsync()).Name, (await recorder.NextAsync()).Name];

        await Assert.That(first.Name).IsEqualTo(SecondTopic);
        await Assert.That(afterFirst).IsEquivalentTo([FirstTopic, PermanentTopic]);
        await Assert.That(expired).IsEquivalentTo([FirstTopic, PermanentTopic]);
    }

    /// <summary>Verifies that a client that starts a new session during a scan keeps it.</summary>
    /// <param name="blocks">Whether the handler that lets the client return blocks the scan.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task EnforceExpiry_KeepsSessionThatReplacedExpiredOneAsync(bool blocks)
    {
        string[] clientIds = ["first", "second"];
        var (server, port) = await StartWithSessionsAsync(clientIds);
        using var owner = server;
        using var connected = new ManualResetEventSlim();
        Task<IMqttClient>? returning = null;
        server.SessionDeletedAsync += eventArgs =>
        {
            if (returning is not null)
            {
                return Task.CompletedTask;
            }

            var other = eventArgs.Id == clientIds[0] ? clientIds[1] : clientIds[0];
            returning = Task.Run(async () =>
            {
                var client = await ServerTestSupport.ConnectAsync(port, other, static builder => builder.WithCleanStart());
                connected.Set();
                return client;
            });
            return blocks && connected.Wait(ServerTestSupport.Timeout) ? Task.CompletedTask : returning;
        };
        var timeProvider = new ServerTimeProvider(TimeProvider.System.GetUtcNow() + Expiry);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        var expired = await recorder.NextAsync();
        using var client = await returning!.WaitAsync(ServerTestSupport.Timeout);
        var next = await ExpireRetainedMessageAsync(server, timeProvider, recorder);

        await Assert.That(expired.Kind).IsEqualTo(MqttExpiryKind.Session);
        await Assert.That(next).IsEqualTo(new(MqttExpiryKind.RetainedMessage, FirstTopic));
        await Assert.That(client.IsConnected).IsTrue();
    }

    /// <summary>Verifies that a scan does not report a session that another caller deleted first.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_SkipsSessionDeletedDuringScanAsync()
    {
        var (server, _) = await StartWithSessionsAsync("first", "second");
        using var owner = server;
        server.SessionDeletedAsync += async _ =>
        {
            foreach (var session in await server.GetSessionsAsync())
            {
                await session.DeleteAsync();
            }
        };
        var timeProvider = new ServerTimeProvider(TimeProvider.System.GetUtcNow() + Expiry);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        var expired = await recorder.NextAsync();
        var next = await ExpireRetainedMessageAsync(server, timeProvider, recorder);

        await Assert.That(expired.Kind).IsEqualTo(MqttExpiryKind.Session);
        await Assert.That(next).IsEqualTo(new(MqttExpiryKind.RetainedMessage, FirstTopic));
    }

    /// <summary>Verifies that a late event of a replaced message does not change the interval of its successor.</summary>
    /// <param name="payload">The payload of the successor.</param>
    /// <param name="qualityOfServiceLevel">The quality of service of the successor.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments("2", MqttQualityOfServiceLevel.AtMostOnce)]
    [Arguments("1", MqttQualityOfServiceLevel.AtLeastOnce)]
    public async Task EnforceExpiry_IgnoresLateEventsOfReplacedMessageAsync(
        string payload,
        MqttQualityOfServiceLevel qualityOfServiceLevel)
    {
        using var server = ServerTestSupport.CreateServer();
        var successor = CreateMessage(FirstTopic, 1, true, payload);
        successor.QualityOfServiceLevel = qualityOfServiceLevel;
        server.ApplicationMessageNotConsumedAsync += eventArgs => ReferenceEquals(eventArgs.ApplicationMessage, successor)
            ? Task.CompletedTask
            : server.InjectApplicationMessage(new(successor), CancellationToken.None);
        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        await server.StartAsync();
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        await InjectAsync(server, FirstTopic, ExpirySeconds);

        timeProvider.Advance(ScanInterval);
        var expired = await recorder.NextAsync();

        await Assert.That(expired.Name).IsEqualTo(FirstTopic);
    }

    /// <summary>Verifies that a scan notices when another handler removes or replaces the next message.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_NoticesChangesDuringScanAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        await server.StartAsync();
        string[] topics = [FirstTopic, SecondTopic, PermanentTopic];
        foreach (var topic in topics)
        {
            await InjectAsync(server, topic, 1);
        }

        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        var changes = Task.CompletedTask;
        server.RetainedMessageChangedAsync += eventArgs =>
        {
            if (eventArgs.ChangedRetainedMessage.Topic == FirstTopic)
            {
                changes = Task.WhenAll(
                    server.UpdateRetainedMessageAsync(new() { Topic = SecondTopic }),
                    server.UpdateRetainedMessageAsync(CreateMessage(PermanentTopic, 0, true, "2")));
            }

            return Task.CompletedTask;
        };

        timeProvider.Advance(ScanInterval);
        var first = await recorder.NextAsync();
        await changes;
        await InjectAsync(server, FirstTopic, 1);
        timeProvider.Advance(ScanInterval);
        var second = await recorder.NextAsync();

        await Assert.That(first.Name).IsEqualTo(FirstTopic);
        await Assert.That(second.Name).IsEqualTo(FirstTopic);
        await Assert.That(await GetRetainedTopicsAsync(server)).IsEquivalentTo([PermanentTopic]);
    }

    /// <summary>Verifies that a broker that stops during a scan does not end the sequence.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_SurvivesStopDuringScanAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        await server.StartAsync();
        var timeProvider = new ServerTimeProvider(DateTimeOffset.UnixEpoch);
        var recorder = new SignalRecorder<MqttExpiryEvent>();
        using var subscription = server.EnforceExpiry(ScanInterval, timeProvider).Subscribe(recorder);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        await InjectAsync(server, FirstTopic, 1);
        await InjectAsync(server, SecondTopic, 1);
        Func<RetainedMessageChangedEventArgs, Task> stop = _ => server.StopAsync(new());
        server.RetainedMessageChangedAsync += stop;

        timeProvider.Advance(ScanInterval);
        _ = await recorder.NextAsync();
        server.RetainedMessageChangedAsync -= stop;
        await server.StartAsync();
        await InjectAsync(server, PermanentTopic, 1);
        timeProvider.Advance(ScanInterval);
        var expired = await recorder.NextAsync();

        await Assert.That(expired.Name).IsEqualTo(PermanentTopic);
    }

    /// <summary>Verifies that impossible scan intervals are rejected and the default clock is accepted.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EnforceExpiry_ValidatesIntervalAsync()
    {
        using var server = ServerTestSupport.CreateServer();

        await Assert.That(server.EnforceExpiry(ScanInterval)).IsNotNull();
        await Assert.That(server.ObserveEnforceExpiry(ScanInterval)).IsNotNull();
        await Assert.That(() => server.EnforceExpiry(TimeSpan.Zero)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => server.ObserveEnforceExpiry(TimeSpan.Zero)).Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>Connects a client once, so that its session remains.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="configure">Configures the session.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static async Task CreateSessionAsync(int port, string clientId, Action<MqttClientOptionsBuilder> configure)
    {
        using var client = await ServerTestSupport.ConnectAsync(port, clientId, configure);
        await client.DisconnectAsync(new(), CancellationToken.None);
    }

    /// <summary>Starts a broker with sessions whose clients are away and whose interval has started.</summary>
    /// <param name="clientIds">The client identifiers.</param>
    /// <returns>The broker and its port.</returns>
    private static async Task<(MqttServer Server, int Port)> StartWithSessionsAsync(params string[] clientIds)
    {
        var port = ServerTestSupport.ReservePort();
        var server = ServerTestSupport.CreateServer(port, static builder => builder.WithPersistentSessions());
        await server.StartAsync();
        foreach (var clientId in clientIds)
        {
            await CreateSessionAsync(port, clientId, static builder => builder.WithSessionExpiryInterval(ExpirySeconds));
        }

        var clients = new SignalRecorder<IReadOnlyList<MqttClientStatusProperties>>();
        using (server.ClientsChanges().Subscribe(clients))
        {
            _ = await clients.NextAsync(static value => value.Count == 0);
        }

        return (server, port);
    }

    /// <summary>Lets a retained message expire, which shows that every earlier removal was reported.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="timeProvider">The clock of the scans.</param>
    /// <param name="recorder">Receives the removals.</param>
    /// <returns>The next reported removal.</returns>
    private static async Task<MqttExpiryEvent> ExpireRetainedMessageAsync(
        MqttServer server,
        ServerTimeProvider timeProvider,
        SignalRecorder<MqttExpiryEvent> recorder)
    {
        await InjectAsync(server, FirstTopic, 1);
        await ServerTestSupport.WaitUntilAsync(() => timeProvider.TimerCount == 1);
        timeProvider.Advance(ScanInterval);
        timeProvider.Advance(ScanInterval);
        return await recorder.NextAsync();
    }

    /// <summary>Injects a retained message.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="expirySeconds">The expiry interval, or zero.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task InjectAsync(MqttServer server, string topic, uint expirySeconds) =>
        server.InjectApplicationMessage(new(CreateMessage(topic, expirySeconds, true)), CancellationToken.None);

    /// <summary>Creates a message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="expirySeconds">The expiry interval, or zero.</param>
    /// <param name="retain">Whether the broker keeps the message.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage CreateMessage(string topic, uint expirySeconds, bool retain) =>
        CreateMessage(topic, expirySeconds, retain, "1");

    /// <summary>Creates a message with a chosen payload.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="expirySeconds">The expiry interval, or zero.</param>
    /// <param name="retain">Whether the broker keeps the message.</param>
    /// <param name="payload">The payload.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage CreateMessage(string topic, uint expirySeconds, bool retain, string payload) =>
        new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithRetainFlag(retain)
            .WithMessageExpiryInterval(expirySeconds)
            .Build();

    /// <summary>Reads the topics of the retained messages.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>The topics.</returns>
    private static async Task<List<string>> GetRetainedTopicsAsync(MqttServer server) =>
        new List<MqttApplicationMessage>(await server.GetRetainedMessagesAsync()).ConvertAll(static message => message.Topic);
}
