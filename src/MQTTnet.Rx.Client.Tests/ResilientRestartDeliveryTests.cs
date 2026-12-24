// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using MQTTnet.Server;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies exactly which messages arrive while the broker or the client restarts again and again.</summary>
[NotInParallel]
public sealed class ResilientRestartDeliveryTests
{
    /// <summary>The number of messages in a test. The topic of each message is its number.</summary>
    private const int MessageCount = 1000;

    /// <summary>The number of restarts in a test.</summary>
    private const int RestartCount = 8;

    /// <summary>The number of messages between two pauses of the producer.</summary>
    private const int BurstSize = 25;

    /// <summary>The topic filter of the client.</summary>
    private const string SubscribedFilter = "restart/commands";

    /// <summary>The time after which the client repeats a request without an answer.</summary>
    /// <remarks>A broker that stops can accept a connection without ever answering or closing it.</remarks>
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Acknowledged messages arrive completely and in order when the broker restarts.</summary>
    /// <param name="qualityOfService">The quality of service.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(MqttQualityOfServiceLevel.AtLeastOnce)]
    [Arguments(MqttQualityOfServiceLevel.ExactlyOnce)]
    public async Task BrokerRestarts_LoseNoAcknowledgedMessageAsync(MqttQualityOfServiceLevel qualityOfService)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var arrivals = RecordArrivals(broker.Server);
        var subscriptionCount = 0;
        broker.Server.ClientSubscribedTopicAsync += args =>
        {
            _ = Interlocked.Add(ref subscriptionCount, args.TopicFilter.Topic == SubscribedFilter ? 1 : 0);
            return Task.CompletedTask;
        };
        using var client = Support.CreateClient(new MqttClientFactory().CreateMqttClient());
        var failedAttempts = new ConcurrentQueue<int>();
        RecordFailedAttempts(client, failedAttempts);
        await client.SubscribeAsync([new() { Topic = SubscribedFilter }]);
        await client.StartAsync(CreateOptions(broker, null));

        await Task.WhenAll(ProduceAsync(client, 0, MessageCount, qualityOfService), RestartDuringArrivalsAsync());
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        var repetitions = await VerifyCompleteSequenceAsync(arrivals);
        await Assert.That(repetitions.IsSubsetOf(failedAttempts)).IsTrue();
        await Assert.That(subscriptionCount).IsEqualTo(RestartCount + 1);

        async Task RestartDuringArrivalsAsync()
        {
            for (var restart = 1; restart <= RestartCount; restart++)
            {
                // The client must be back before the next restart, otherwise two restarts cause only one new connection.
                var expectedCount = restart * MessageCount / (RestartCount + 1);
                var expectedSubscriptions = restart;
                await Support.WaitUntilAsync(() =>
                    arrivals.Count >= expectedCount && Volatile.Read(ref subscriptionCount) >= expectedSubscriptions);
                await RestartAsync(broker.Server);
            }
        }
    }

    /// <summary>Messages without an acknowledgement can be lost by a restart but never arrive twice or in another order.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task BrokerRestarts_RepeatNoUnacknowledgedMessageAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var arrivals = RecordArrivals(broker.Server);
        using var client = Support.CreateClient(new MqttClientFactory().CreateMqttClient());
        await client.StartAsync(CreateOptions(broker, null));

        const int batchSize = MessageCount / RestartCount;
        for (var restart = 0; restart < RestartCount; restart++)
        {
            await Support.WaitUntilAsync(() => client.IsConnected);
            await Task.WhenAll(ProduceAsync(client, restart * batchSize, batchSize, MqttQualityOfServiceLevel.AtMostOnce), RestartAsync(broker.Server));
        }

        // An acknowledged message at the end proves that the earlier ones have arrived or are lost.
        await ProduceAsync(client, MessageCount, 1, MqttQualityOfServiceLevel.AtLeastOnce);
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        var received = arrivals.ToArray();
        for (var index = 1; index < received.Length; index++)
        {
            await Assert.That(received[index]).IsGreaterThan(received[index - 1]);
        }

        await Assert.That(received[^1]).IsEqualTo(MessageCount);
    }

    /// <summary>The next client continues with the stored messages of a client that ended at any time.</summary>
    /// <param name="stopsBeforeDisposal">Whether each client stops before its disposal.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ClientRestarts_LoseNoStoredMessageAsync(bool stopsBeforeDisposal)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var arrivals = RecordArrivals(broker.Server);
        using var directory = new TemporaryDirectory();
        var storage = new FileResilientMqttClientStorage(directory.GetPath("queue.json"));
        var failedAttempts = new ConcurrentQueue<int>();

        const int batchSize = MessageCount / RestartCount;
        for (var restart = 0; restart < RestartCount; restart++)
        {
            using var client = Support.CreateClient(new MqttClientFactory().CreateMqttClient());
            RecordFailedAttempts(client, failedAttempts);
            await client.StartAsync(CreateOptions(broker, storage));
            await ProduceAsync(client, restart * batchSize, batchSize, MqttQualityOfServiceLevel.AtLeastOnce);
            var expectedCount = restart * batchSize;
            await Support.WaitUntilAsync(() => arrivals.Count >= expectedCount);
            await (stopsBeforeDisposal ? client.StopAsync() : Task.CompletedTask);
        }

        using var lastClient = Support.CreateClient(new MqttClientFactory().CreateMqttClient());
        RecordFailedAttempts(lastClient, failedAttempts);
        await lastClient.StartAsync(CreateOptions(broker, storage));
        await Support.WaitUntilAsync(() => lastClient.PendingApplicationMessagesCount == 0);
        await lastClient.StopAsync();

        var repetitions = await VerifyCompleteSequenceAsync(arrivals);
        await Assert.That(repetitions.IsSubsetOf(failedAttempts)).IsTrue();
        await Assert.That((await storage.LoadQueuedMessagesAsync()).Count).IsEqualTo(0);
    }

    /// <summary>Records the numbers of the messages that reach the broker.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>The numbers in arrival order.</returns>
    private static ConcurrentQueue<int> RecordArrivals(MqttServer server)
    {
        var arrivals = new ConcurrentQueue<int>();
        server.InterceptingPublishAsync += args =>
        {
            arrivals.Enqueue(GetNumber(args.ApplicationMessage));
            return Task.CompletedTask;
        };
        return arrivals;
    }

    /// <summary>Records the numbers of the messages whose publication failed at least once.</summary>
    /// <param name="client">The client.</param>
    /// <param name="failedAttempts">Receives the numbers.</param>
    private static void RecordFailedAttempts(IResilientMqttClient client, ConcurrentQueue<int> failedAttempts) =>
        client.ApplicationMessageProcessedEvent += (_, args) =>
        {
            if (!args.IsSuccess)
            {
                failedAttempts.Enqueue(GetNumber(args.ApplicationMessage.ApplicationMessage!));
            }
        };

    /// <summary>Gets the number of a message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetNumber(MqttApplicationMessage message) => int.Parse(message.Topic, CultureInfo.InvariantCulture);

    /// <summary>Creates options with short delays for a real broker.</summary>
    /// <param name="broker">The broker.</param>
    /// <param name="storage">The storage of the queue, if any.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ResilientMqttClientOptions CreateOptions(LiveMqttBroker broker, IResilientMqttClientStorage? storage) => Support.CreateOptions(options =>
    {
        options.ClientOptions = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", broker.Port).WithTimeout(AnswerTimeout).Build();
        options.PublishRetryDelay = options.AutoReconnectDelay;
        options.Storage = storage;
    });

    /// <summary>Queues numbered messages in bursts.</summary>
    /// <param name="client">The client.</param>
    /// <param name="first">The first number.</param>
    /// <param name="count">The number of messages.</param>
    /// <param name="qualityOfService">The quality of service.</param>
    /// <returns>A task that completes when all messages are queued.</returns>
    private static async Task ProduceAsync(IResilientMqttClient client, int first, int count, MqttQualityOfServiceLevel qualityOfService)
    {
        for (var number = first; number < first + count; number++)
        {
            await client.EnqueueAsync(new MqttApplicationMessage { Topic = number.ToString(CultureInfo.InvariantCulture), QualityOfServiceLevel = qualityOfService });
            if (number % BurstSize == 0)
            {
                await Task.Delay(1);
            }
        }
    }

    /// <summary>Stops a broker and starts it again on the same port.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>A task that completes when the broker is started.</returns>
    private static async Task RestartAsync(MqttServer server)
    {
        await server.StopAsync(new()).WaitAsync(Support.OperationTimeout);
        await server.StartAsync().WaitAsync(Support.OperationTimeout);
    }

    /// <summary>Verifies that every message arrived and that no message arrived before an earlier one.</summary>
    /// <param name="arrivals">The numbers in arrival order.</param>
    /// <returns>The numbers of the messages that arrived more than once.</returns>
    private static async Task<HashSet<int>> VerifyCompleteSequenceAsync(ConcurrentQueue<int> arrivals)
    {
        List<int> sequence = [];
        HashSet<int> repetitions = [];
        foreach (var number in arrivals)
        {
            if (sequence.Count > 0 && sequence[^1] == number)
            {
                _ = repetitions.Add(number);
            }
            else
            {
                sequence.Add(number);
            }
        }

        await Assert.That(sequence.Count).IsEqualTo(MessageCount);
        for (var index = 0; index < MessageCount; index++)
        {
            await Assert.That(sequence[index]).IsEqualTo(index);
        }

        return repetitions;
    }
}
