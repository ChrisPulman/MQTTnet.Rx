// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using MQTTnet.Exceptions;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the order of the work and of the notifications when a connection is lost and restored.</summary>
[NotInParallel]
public sealed class ResilientConnectionStateTests
{
    /// <summary>The topic of a subscription.</summary>
    private const string SubscribedTopic = "state/subscription";

    /// <summary>The topic of a message.</summary>
    private const string PublishedTopic = "state/message";

    /// <summary>The identifier of the client.</summary>
    private const string ClientId = "state-client";

    /// <summary>The number of attempts after a lost connection.</summary>
    private const int Attempts = 3;

    /// <summary>The time in which wrong code would continue too early.</summary>
    private static readonly TimeSpan ObservationTime = TimeSpan.FromMilliseconds(100);

    /// <summary>The scripted failure of a request.</summary>
    private static readonly MqttCommunicationException Outage = new("scripted outage");

    /// <summary>A connection that is lost while the observers learn about it is reported as well.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ConnectionLostDuringANotification_IsReportedAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var states = new ConcurrentQueue<bool>();
        client.ConnectionStateChangedEvent += (_, _) =>
        {
            states.Enqueue(client.IsConnected);
            transport.ConnectHandler = static (_, _) => Task.FromException<MqttClientConnectResult>(Outage);
            transport.SetConnected(false);
        };

        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => transport.ConnectCount > Attempts);
        await client.StopAsync();

        await Assert.That(string.Join(',', states)).IsEqualTo("True,False");
    }

    /// <summary>The publisher of a lost connection does not send before the next connection has its subscriptions.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PublisherOfALostConnection_WaitsForTheSubscriptionsAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var order = new ConcurrentQueue<string>();
        var restoring = Support.CreateSignal();
        var release = Support.CreateSignal();
        transport.PublishHandler = (message, _) =>
        {
            if (transport.PublishedMessages.Count == 1)
            {
                transport.SetConnected(false);
                return Task.FromException<MqttClientPublishResult>(Outage);
            }

            order.Enqueue(message.Topic);
            return Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success));
        };
        transport.SubscribeHandler = async (options, _) =>
        {
            if (transport.SubscribeRequests.Count > 1)
            {
                restoring.SetResult();
                await release.Task;
            }

            order.Enqueue(options.TopicFilters[0].Topic);
            return Support.CreateSubscribeResult(options, MqttClientSubscribeResultCode.GrantedQoS1);
        };

        await client.SubscribeAsync([new() { Topic = SubscribedTopic }]);
        await client.StartAsync(Support.CreateOptions(static options => options.PublishRetryDelay = TimeSpan.Zero));
        await client.EnqueueAsync(Support.CreateMessage(PublishedTopic));
        await restoring.Task.WaitAsync(Support.OperationTimeout);
        await Task.Delay(ObservationTime);
        release.SetResult();
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(string.Join(',', order)).IsEqualTo($"{SubscribedTopic},{SubscribedTopic},{PublishedTopic}");
    }

    /// <summary>A message handler that still runs when the connection is lost does not use up the connection attempts.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task BusyMessageHandler_DoesNotUseUpTheConnectionAttemptsAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        using var client = Support.CreateClient(new MqttClientFactory().CreateMqttClient());
        var handling = Support.CreateSignal();
        var release = Support.CreateSignal();
        var failures = new ConcurrentQueue<Exception?>();
        client.ConnectingFailedEvent += (_, args) => failures.Enqueue(args.Exception);
        using var registration = client.RegisterApplicationMessageReceivedHandler(async (_, _) =>
        {
            _ = handling.TrySetResult();
            await release.Task;
        });

        await client.SubscribeAsync([new() { Topic = SubscribedTopic }]);
        await client.StartAsync(Support.CreateOptions(options =>
        {
            options.ClientOptions = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", broker.Port).WithClientId(ClientId).Build();
            options.ReconnectPolicy = MqttReconnectPolicy.Fixed(TimeSpan.FromMilliseconds(1), Attempts);
        }));
        await client.EnqueueAsync(Support.CreateMessage(SubscribedTopic));
        await handling.Task.WaitAsync(Support.OperationTimeout);
        await broker.Server.DisconnectClientAsync(ClientId, new());
        await Support.WaitUntilAsync(() => !client.IsConnected);
        await Task.Delay(ObservationTime);
        release.SetResult();
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.StopAsync();

        await Assert.That(failures).IsEmpty();
    }

    /// <summary>A stop in the disconnected handler of a running attempt waits for the end of the attempt.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StopInADisconnectedHandler_WaitsForTheRunningAttemptAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var stopping = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = Support.CreateSignal();
        using var registration = client.RegisterDisconnectedHandler((_, _) =>
        {
            stopping.SetResult(client.StopAsync());
            return ValueTask.CompletedTask;
        });
        transport.ConnectHandler = async (_, _) =>
        {
            // MQTTnet raises the event on its own thread, which inherits the context of the attempt.
            _ = Task.Run(() => transport.DropConnectionAsync(false), CancellationToken.None);
            await release.Task;
            throw Outage;
        };

        await client.StartAsync(Support.CreateOptions());
        var stop = await stopping.Task.WaitAsync(Support.OperationTimeout);
        await Task.Delay(ObservationTime);
        var isStoppedEarly = stop.IsCompleted;
        release.SetResult();
        await stop.WaitAsync(Support.OperationTimeout);

        await Assert.That(isStoppedEarly).IsFalse();
        await Assert.That(client.IsStarted).IsFalse();
    }
}
