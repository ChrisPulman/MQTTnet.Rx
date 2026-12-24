// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the delays and the end of the reconnection attempts.</summary>
[NotInParallel]
public sealed class ResilientReconnectPolicyTests
{
    /// <summary>The topic of the queued message.</summary>
    private const string Topic = "reconnect/message";

    /// <summary>The number of failures before the scripted server accepts the connection.</summary>
    private const int Failures = 3;

    /// <summary>The first delay of the policy.</summary>
    private static readonly TimeSpan InitialDelay = TimeSpan.FromHours(1);

    /// <summary>The scripted network failure.</summary>
    private static readonly MqttCommunicationException Outage = new("scripted outage");

    /// <summary>The delays follow the policy, and a connection resets the attempt number.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Policy_SetsTheDelayOfEachAttemptAsync()
    {
        var timeProvider = new RecordingTimeProvider();
        using var transport = new ScriptedMqttClient();
        transport.ConnectHandler = (_, _) => transport.ConnectCount is <= Failures or Failures + (1 + 1)
            ? Task.FromException<MqttClientConnectResult>(Outage)
            : Task.FromResult(new MqttClientConnectResult());
        using var client = Support.CreateClient(transport);
        var failures = new ConcurrentQueue<ConnectingFailedEventArgs>();
        client.ConnectingFailedEvent += (_, args) => failures.Enqueue(args);

        await client.StartAsync(CreateOptions(new(InitialDelay, TimeSpan.MaxValue, 1 + 1, 0, 0), timeProvider));
        await Support.WaitUntilAsync(() => client.IsConnected);
        transport.SetConnected(false);
        await Support.WaitUntilAsync(() => failures.Count == Failures + 1 && client.IsConnected);
        await client.StopAsync();

        await Assert.That(timeProvider.GetDelays()).IsEqualTo("01:00:00,02:00:00,04:00:00,01:00:00");
        await Assert.That(string.Join(',', Array.ConvertAll(failures.ToArray(), static args => $"{args.Attempt}:{args.RetryDelay}")))
            .IsEqualTo("1:01:00:00,2:02:00:00,3:04:00:00,1:01:00:00");
    }

    /// <summary>Without a policy each attempt waits the fixed delay.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task MissingPolicy_UsesTheFixedDelayAsync()
    {
        var timeProvider = new RecordingTimeProvider();
        using var transport = new ScriptedMqttClient();
        transport.ConnectHandler = (_, _) => transport.ConnectCount <= Failures
            ? Task.FromException<MqttClientConnectResult>(Outage)
            : Task.FromResult(new MqttClientConnectResult());
        using var client = Support.CreateClient(transport);

        await client.StartAsync(CreateOptions(null, timeProvider));
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.StopAsync();

        await Assert.That(timeProvider.GetDelays()).IsEqualTo("01:00:00,01:00:00,01:00:00");
    }

    /// <summary>A refusal that a retry cannot fix ends the attempts and keeps the queue for the next start.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PermanentRefusal_EndsTheAttemptsAndKeepsTheQueueAsync()
    {
        using var transport = new ScriptedMqttClient
        {
            ConnectHandler = static (_, _) => Task.FromResult(new MqttClientConnectResult { ResultCode = MqttClientConnectResultCode.BadUserNameOrPassword }),
        };
        using var client = Support.CreateClient(transport);
        var failures = new ConcurrentQueue<ConnectingFailedEventArgs>();
        client.ConnectingFailedEvent += (_, args) => failures.Enqueue(args);
        var options = CreateOptions(MqttReconnectPolicy.Exponential(InitialDelay, InitialDelay, 0), new());

        await client.StartAsync(options);
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        await client.SubscribeAsync([new() { Topic = Topic }]);
        await Support.WaitUntilAsync(() => !client.IsStarted);
        var failure = failures.ToArray()[0];
        await Assert.That(failures.Count).IsEqualTo(1);
        await Assert.That(failure.RetryDelay).IsNull();
        await Assert.That(failure.Exception).IsTypeOf<MqttClientConnectRejectedException>();
        await Assert.That(client.PendingApplicationMessagesCount).IsEqualTo(1);

        transport.ConnectHandler = null;
        await client.StartAsync(options);
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo(Topic);
        await Assert.That(Support.GetSubscribedTopics(transport)).IsEqualTo(Topic);
    }

    /// <summary>A stop after the last attempt clears the subscriptions as any other stop.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StopAfterTheLastAttempt_ClearsTheSubscriptionsAsync()
    {
        using var transport = new ScriptedMqttClient { ConnectHandler = static (_, _) => Task.FromException<MqttClientConnectResult>(Outage) };
        using var client = Support.CreateClient(transport);
        var options = CreateOptions(MqttReconnectPolicy.Fixed(InitialDelay, 1), new());
        await client.StartAsync(options);
        await client.SubscribeAsync([new() { Topic = Topic }]);
        await Support.WaitUntilAsync(() => !client.IsStarted);

        await client.StopAsync();
        transport.ConnectHandler = null;
        await client.StartAsync(options);
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(transport.SubscribeRequests.Count).IsEqualTo(0);
    }

    /// <summary>A failing policy does not end the attempts.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailingPolicy_FallsBackToTheFixedDelayAsync()
    {
        var timeProvider = new RecordingTimeProvider();
        using var transport = new ScriptedMqttClient();
        transport.ConnectHandler = (_, _) => transport.ConnectCount == 1
            ? Task.FromException<MqttClientConnectResult>(Outage)
            : Task.FromResult(new MqttClientConnectResult());
        using var client = Support.CreateClient(transport);
        var policy = MqttReconnectPolicy.Fixed(TimeSpan.Zero, 0) with { ShouldRetry = static _ => throw new InvalidOperationException("scripted policy failure") };

        await client.StartAsync(CreateOptions(policy, timeProvider));
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.StopAsync();

        await Assert.That(timeProvider.GetDelays()).IsEqualTo("01:00:00");
    }

    /// <summary>A failing clock does not end the attempts.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailingClock_DoesNotEndTheAttemptsAsync()
    {
        var timeProvider = new RecordingTimeProvider();
        timeProvider.FailNextTimer();
        using var transport = new ScriptedMqttClient();
        transport.ConnectHandler = (_, _) => transport.ConnectCount == 1
            ? Task.FromException<MqttClientConnectResult>(Outage)
            : Task.FromResult(new MqttClientConnectResult());
        using var client = Support.CreateClient(transport);

        await client.StartAsync(CreateOptions(null, timeProvider));
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.StopAsync();

        await Assert.That(transport.ConnectCount).IsEqualTo(1 + 1);
    }

    /// <summary>The details of a failure without retry information use neutral values.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailureWithoutRetryDetails_UsesNeutralValuesAsync()
    {
        var args = new ConnectingFailedEventArgs(null, Outage);

        await Assert.That(args.Exception).IsSameReferenceAs(Outage);
        await Assert.That(args.Attempt).IsEqualTo(0);
        await Assert.That(args.RetryDelay).IsNull();
    }

    /// <summary>Creates options with a policy.</summary>
    /// <param name="policy">The policy.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ResilientMqttClientOptions CreateOptions(MqttReconnectPolicy? policy, RecordingTimeProvider timeProvider) => Support.CreateOptions(options =>
    {
        options.AutoReconnectDelay = InitialDelay;
        options.ReconnectPolicy = policy;
        options.TimeProvider = timeProvider;
    });
}
