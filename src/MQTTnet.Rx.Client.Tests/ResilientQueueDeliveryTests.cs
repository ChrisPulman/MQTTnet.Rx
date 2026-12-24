// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that the resilient queue never blocks, loses or duplicates messages.</summary>
[NotInParallel]
public sealed class ResilientQueueDeliveryTests
{
    /// <summary>The first topic.</summary>
    private const string First = "queue/first";

    /// <summary>The second topic.</summary>
    private const string Second = "queue/second";

    /// <summary>The third topic.</summary>
    private const string Third = "queue/third";

    /// <summary>The queue limit of the overflow tests.</summary>
    private const int SmallLimit = 2;

    /// <summary>A message that the client can never send is reported and does not block later messages.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task UnsupportedMessage_IsReportedAndDoesNotBlockTheQueueAsync()
    {
        using var transport = new ScriptedMqttClient
        {
            PublishHandler = static (message, _) => message.Topic == First
                ? Task.FromException<MqttClientPublishResult>(new NotSupportedException("scripted feature"))
                : Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success)),
        };
        var storage = new ScriptedQueueStorage();
        using var client = Support.CreateClient(transport);
        var processed = new ConcurrentQueue<ApplicationMessageProcessedEventArgs>();
        client.ApplicationMessageProcessedEvent += (_, args) => processed.Enqueue(args);

        await client.StartAsync(Support.CreateOptions(options => options.Storage = storage));
        await client.EnqueueAsync(Support.CreateMessage(First));
        await client.EnqueueAsync(Support.CreateMessage(Second));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0 && processed.Count == SmallLimit);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo($"{First},{Second}");
        await Assert.That(processed.ToArray()[0].Exception).IsTypeOf<NotSupportedException>();
        await Assert.That(storage.GetTopics()).IsEqualTo(string.Empty);
    }

    /// <summary>An observer that throws does not stop the publisher.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ProcessedObserverFailure_DoesNotStopThePublisherAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        client.ApplicationMessageProcessedEvent += static (_, _) => throw new InvalidOperationException("scripted observer");
        using var registration = client.RegisterApplicationMessageProcessedHandler(
            static (_, _) => ValueTask.FromException(new InvalidOperationException("scripted handler")));

        // The next connection check would start a publisher that ended, so it must be far away.
        await client.StartAsync(Support.CreateOptions(static options => options.ConnectionCheckInterval = TimeSpan.FromHours(1)));
        await client.EnqueueAsync(Support.CreateMessage(First));
        await client.EnqueueAsync(Support.CreateMessage(Second));
        await client.EnqueueAsync(Support.CreateMessage(Third));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo($"{First},{Second},{Third}");
    }

    /// <summary>An awaited handler that fails does not keep the later handlers from running.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ProcessedHandlerFailure_DoesNotAffectTheOtherHandlersAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var notified = new ConcurrentQueue<string>();
        using var failing = client.RegisterApplicationMessageProcessedHandler(
            static (_, _) => ValueTask.FromException(new InvalidOperationException("scripted handler")));
        using var working = client.RegisterApplicationMessageProcessedHandler((args, _) =>
        {
            notified.Enqueue(args.ApplicationMessage.ApplicationMessage!.Topic);
            return ValueTask.CompletedTask;
        });

        await client.StartAsync(Support.CreateOptions());
        await client.EnqueueAsync(Support.CreateMessage(First));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(string.Join(',', notified)).IsEqualTo(First);
    }

    /// <summary>A refused message is not reported as delivered.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RefusedMessage_IsReportedWithAnExceptionAsync()
    {
        using var transport = new ScriptedMqttClient { PublishHandler = RefuseMessageAsync };
        using var client = Support.CreateClient(transport);
        var processed = new ConcurrentQueue<ApplicationMessageProcessedEventArgs>();
        client.ApplicationMessageProcessedEvent += (_, args) => processed.Enqueue(args);

        await client.StartAsync(Support.CreateOptions());
        await client.EnqueueAsync(Support.CreateMessage(First));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0 && !processed.IsEmpty);
        await client.StopAsync();

        await Assert.That(processed.ToArray()[0].Exception).IsNotNull();
    }

    /// <summary>A message that is queued during the storage load neither replaces nor duplicates stored messages.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EnqueueDuringLoad_KeepsStoredMessagesInOrderAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var release = Support.CreateSignal();
        var storage = new ScriptedQueueStorage(Support.CreateMessage(First)) { LoadGate = release.Task };

        var starting = client.StartAsync(Support.CreateOptions(options => options.Storage = storage));
        await storage.LoadStarted.Task.WaitAsync(Support.OperationTimeout);
        var enqueuing = client.EnqueueAsync(Support.CreateMessage(Second));
        release.SetResult();
        await starting.WaitAsync(Support.OperationTimeout);
        await enqueuing.WaitAsync(Support.OperationTimeout);
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo($"{First},{Second}");
        await Assert.That(storage.GetTopics()).IsEqualTo(string.Empty);
    }

    /// <summary>A message that is queued while the client is stopped is sent once after a restart.</summary>
    /// <param name="useStorage">Whether the queue is stored.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task EnqueueWhileStopped_IsPublishedOnceAfterRestartAsync(bool useStorage)
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var options = Support.CreateOptions(value => value.Storage = useStorage ? new ScriptedQueueStorage() : null);

        await client.StartAsync(options);
        await client.StopAsync();
        await client.EnqueueAsync(Support.CreateMessage(First));
        await client.StartAsync(options);
        await client.EnqueueAsync(Support.CreateMessage(Second));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo($"{First},{Second}");
    }

    /// <summary>A message queued without storage is kept when the next run uses storage.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EnqueueWithoutStorage_IsStoredByTheNextRunAsync()
    {
        using var transport = new ScriptedMqttClient { ConnectHandler = RefuseConnectionAsync };
        using var client = Support.CreateClient(transport);
        var storage = new ScriptedQueueStorage(Support.CreateMessage(First));

        await client.StartAsync(Support.CreateOptions());
        await client.StopAsync();
        await client.EnqueueAsync(Support.CreateMessage(Second));
        await client.StartAsync(Support.CreateOptions(options => options.Storage = storage));

        await Assert.That(client.PendingApplicationMessagesCount).IsEqualTo(SmallLimit);
        await Assert.That(storage.GetTopics()).IsEqualTo($"{First},{Second}");
    }

    /// <summary>A restored queue respects the configured limit and strategy.</summary>
    /// <param name="strategy">The overflow strategy.</param>
    /// <param name="expected">The topics that stay queued.</param>
    /// <param name="skippedTopic">The topic that is dropped.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(MqttPendingMessagesOverflowStrategy.DropOldestQueuedMessage, $"{Second},{Third}", First)]
    [Arguments(MqttPendingMessagesOverflowStrategy.DropNewMessage, $"{First},{Second}", Third)]
    public async Task RestoredQueue_IsTrimmedToTheLimitAsync(
        MqttPendingMessagesOverflowStrategy strategy,
        string expected,
        string skippedTopic)
    {
        using var transport = new ScriptedMqttClient { ConnectHandler = RefuseConnectionAsync };
        using var client = Support.CreateClient(transport);
        var storage = new ScriptedQueueStorage(
            Support.CreateMessage(First),
            Support.CreateMessage(Second),
            Support.CreateMessage(Third));
        var skipped = new ConcurrentQueue<string?>();
        client.ApplicationMessageSkippedEvent += (_, args) => skipped.Enqueue(args.ApplicationMessage.ApplicationMessage?.Topic);

        await client.StartAsync(Support.CreateOptions(options =>
        {
            options.Storage = storage;
            options.MaxPendingMessages = SmallLimit;
            options.PendingMessagesOverflowStrategy = strategy;
        }));

        await Assert.That(client.PendingApplicationMessagesCount).IsEqualTo(SmallLimit);
        await Assert.That(storage.GetTopics()).IsEqualTo(expected);
        await Assert.That(string.Join(',', skipped)).IsEqualTo(skippedTopic);
    }

    /// <summary>A message that cannot be stored is not queued, so a retry by the caller does not duplicate it.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailedSave_DoesNotQueueTheMessageAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var storage = new ScriptedQueueStorage { BeforeSave = static () => throw new IOException("scripted disk") };
        await client.StartAsync(Support.CreateOptions(options => options.Storage = storage));

        await Assert.That(async () => await client.EnqueueAsync(Support.CreateMessage(First))).Throws<IOException>();
        await Assert.That(client.PendingApplicationMessagesCount).IsEqualTo(0);
        storage.BeforeSave = null;
        await client.EnqueueAsync(Support.CreateMessage(First));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo(First);
        await Assert.That(storage.GetTopics()).IsEqualTo(string.Empty);
    }

    /// <summary>A message that the queue drops while it is sent does not remove another message.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task OverflowDuringAPublication_KeepsTheNewMessageAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var publishing = Support.CreateSignal();
        var release = Support.CreateSignal();
        transport.PublishHandler = async (_, _) =>
        {
            _ = publishing.TrySetResult();
            await release.Task;
            return Support.CreatePublishResult(MqttClientPublishReasonCode.Success);
        };

        await client.StartAsync(Support.CreateOptions(static options =>
        {
            options.MaxPendingMessages = 1;
            options.PendingMessagesOverflowStrategy = MqttPendingMessagesOverflowStrategy.DropOldestQueuedMessage;
        }));
        await client.EnqueueAsync(Support.CreateMessage(First));
        await publishing.Task.WaitAsync(Support.OperationTimeout);
        await client.EnqueueAsync(Support.CreateMessage(Second));
        release.SetResult();
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo($"{First},{Second}");
    }

    /// <summary>A storage that cannot remove a published message does not end the publisher.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailedRemoval_DoesNotStopThePublisherAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var storage = new ScriptedQueueStorage(Support.CreateMessage(First), Support.CreateMessage(Second));
        storage.BeforeSave = () =>
        {
            if (storage.SaveCount == 1)
            {
                throw new IOException("scripted save failure");
            }
        };

        await client.StartAsync(Support.CreateOptions(options => options.Storage = storage));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo($"{First},{Second}");
        await Assert.That(storage.GetTopics()).IsEqualTo(string.Empty);
    }

    /// <summary>A run without storage does not write to the storage of the previous run.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RestartWithoutStorage_DoesNotUseThePreviousStorageAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var storage = new ScriptedQueueStorage();

        await client.StartAsync(Support.CreateOptions(options => options.Storage = storage));
        await client.StopAsync();
        var saveCount = storage.SaveCount;
        await client.StartAsync(Support.CreateOptions());
        await client.EnqueueAsync(Support.CreateMessage(First));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(storage.SaveCount).IsEqualTo(saveCount);
    }

    /// <summary>Refuses a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels the publication.</param>
    /// <returns>The refused publication.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<MqttClientPublishResult> RefuseMessageAsync(MqttApplicationMessage message, CancellationToken cancellationToken) =>
        Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.NotAuthorized));

    /// <summary>Fails a connection attempt.</summary>
    /// <param name="options">The connection options.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The failed attempt.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<MqttClientConnectResult> RefuseConnectionAsync(MqttClientOptions options, CancellationToken cancellationToken) =>
        Task.FromException<MqttClientConnectResult>(new IOException("scripted outage"));
}
