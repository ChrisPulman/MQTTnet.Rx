// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that subscription changes reach the broker in spite of failures.</summary>
[NotInParallel]
public sealed class ResilientSubscriptionSynchronizationTests
{
    /// <summary>The first topic.</summary>
    private const string First = "synchronization/first";

    /// <summary>The second topic.</summary>
    private const string Second = "synchronization/second";

    /// <summary>The third topic.</summary>
    private const string Third = "synchronization/third";

    /// <summary>The expected number of requests after one repetition.</summary>
    private const int TwoRequests = 2;

    /// <summary>A subscribe request that is lost with the connection is repeated in a resumed session.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LostSubscribe_IsRepeatedAfterTheSessionResumesAsync()
    {
        using var transport = new ScriptedMqttClient { ConnectHandler = ResumeSessionAsync };
        using var client = Support.CreateClient(transport);
        transport.SubscribeHandler = (_, _) =>
        {
            transport.SubscribeHandler = null;
            transport.SetConnected(false);
            return Task.FromException<MqttClientSubscribeResult>(new MqttCommunicationException("scripted loss"));
        };

        await client.StartAsync(Support.CreateOptions());
        await client.SubscribeAsync([new() { Topic = First }]);
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count >= TwoRequests);
        await client.StopAsync();

        await Assert.That(Support.GetSubscribedTopics(transport)).IsEqualTo($"{First},{First}");
    }

    /// <summary>An unsubscribe request that is lost with the connection is repeated in a resumed session.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LostUnsubscribe_IsRepeatedAfterTheSessionResumesAsync()
    {
        using var transport = new ScriptedMqttClient { ConnectHandler = ResumeSessionAsync };
        using var client = Support.CreateClient(transport);
        transport.UnsubscribeHandler = (_, _) =>
        {
            transport.UnsubscribeHandler = null;
            transport.SetConnected(false);
            return Task.FromException<MqttClientUnsubscribeResult>(new MqttCommunicationException("scripted loss"));
        };

        await client.StartAsync(Support.CreateOptions());
        await client.UnsubscribeAsync([First]);
        await Support.WaitUntilAsync(() => transport.UnsubscribeRequests.Count >= TwoRequests);
        await client.StopAsync();

        await Assert.That(transport.UnsubscribeRequests.Count).IsEqualTo(TwoRequests);
    }

    /// <summary>A filter that the client cannot send does not affect the other filters, also after a reconnect.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task UnsupportedFilter_DoesNotAffectOtherFiltersAsync()
    {
        using var transport = new ScriptedMqttClient
        {
            SubscribeHandler = static (options, _) => options.TopicFilters.Exists(static filter => filter.NoLocal)
                ? Task.FromException<MqttClientSubscribeResult>(new NotSupportedException("scripted feature"))
                : Task.FromResult(Support.CreateSubscribeResult(options, MqttClientSubscribeResultCode.GrantedQoS0)),
        };
        using var client = Support.CreateClient(transport);
        var granted = new ConcurrentQueue<string>();
        var failures = new ConcurrentQueue<ResilientProcessFailedEventArgs>();
        client.SynchronizingSubscriptionsFailedEvent += (_, args) => failures.Enqueue(args);
        client.SubscriptionsChangedEvent += (_, args) =>
        {
            foreach (var result in args.SubscribeResult)
            {
                foreach (var item in result.Items)
                {
                    granted.Enqueue(item.TopicFilter.Topic);
                }
            }
        };

        await client.SubscribeAsync([new() { Topic = First }, new() { Topic = Second, NoLocal = true }]);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => granted.Count == 1);
        transport.SetConnected(false);
        await Support.WaitUntilAsync(() => granted.Count == TwoRequests);
        await client.StopAsync();

        await Assert.That(string.Join(',', granted)).IsEqualTo($"{First},{First}");
        await Assert.That(failures.Count).IsEqualTo(1);
        await Assert.That(string.Join(',', failures.ToArray()[0].AddedSubscriptions)).IsEqualTo(Second);
    }

    /// <summary>A protocol violation of the server does not remove the subscription whose answer was pending.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ProtocolViolationOfTheServer_KeepsTheSubscriptionAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        transport.SubscribeHandler = (_, _) =>
        {
            transport.SubscribeHandler = null;
            transport.SetConnected(false);
            return Task.FromException<MqttClientSubscribeResult>(new MqttProtocolViolationException("scripted inbound packet"));
        };

        await client.SubscribeAsync([new() { Topic = First }]);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count >= TwoRequests);
        await client.StopAsync();

        await Assert.That(Support.GetSubscribedTopics(transport)).IsEqualTo($"{First},{First}");
    }

    /// <summary>A filter that is too long for the protocol is reported once and does not affect the other filters.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task TooLongFilter_IsReportedAndRemovedAsync()
    {
        var tooLong = new string('x', ushort.MaxValue + 1);
        using var transport = new ScriptedMqttClient
        {
            SubscribeHandler = (options, _) => options.TopicFilters.Exists(filter => filter.Topic == tooLong)
                ? Task.FromException<MqttClientSubscribeResult>(new MqttProtocolViolationException("scripted length"))
                : Task.FromResult(Support.CreateSubscribeResult(options, MqttClientSubscribeResultCode.GrantedQoS0)),
        };
        using var client = Support.CreateClient(transport);
        var failures = new ConcurrentQueue<ResilientProcessFailedEventArgs>();
        client.SynchronizingSubscriptionsFailedEvent += (_, args) => failures.Enqueue(args);

        await client.SubscribeAsync([new() { Topic = tooLong }, new() { Topic = Second }]);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => !failures.IsEmpty && transport.SubscribeRequests.Count > TwoRequests);
        await client.SubscribeAsync([new() { Topic = Third }]);
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.ToArray()[^1].TopicFilters[0].Topic == Third);
        await client.StopAsync();

        await Assert.That(failures.Count).IsEqualTo(1);
        await Assert.That(Support.GetSubscribedTopics(transport)).EndsWith($"{Second},{Third}");
    }

    /// <summary>Subscriptions that were requested offline are sent before queued messages.</summary>
    /// <param name="isSessionPresent">Whether the broker resumes the session.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task OfflineSubscriptions_AreSentBeforeQueuedMessagesAsync(bool isSessionPresent)
    {
        var order = new ConcurrentQueue<string>();
        var connecting = Support.CreateSignal();
        using var transport = new ScriptedMqttClient
        {
            ConnectHandler = async (_, _) =>
            {
                await connecting.Task;
                return new() { IsSessionPresent = isSessionPresent };
            },
            SubscribeHandler = async (options, _) =>
            {
                await Task.Yield();
                order.Enqueue("subscribe");
                return Support.CreateSubscribeResult(options, MqttClientSubscribeResultCode.GrantedQoS0);
            },
            PublishHandler = (_, _) =>
            {
                order.Enqueue("publish");
                return Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success));
            },
        };
        using var client = Support.CreateClient(transport);

        await client.SubscribeAsync([new() { Topic = First }]);
        await client.StartAsync(Support.CreateOptions());
        await client.EnqueueAsync(Support.CreateMessage(First));
        connecting.SetResult();
        await Support.WaitUntilAsync(() => order.Count == TwoRequests);
        await client.StopAsync();

        await Assert.That(string.Join(',', order)).IsEqualTo("subscribe,publish");
    }

    /// <summary>An observer that throws does not stop the remaining batches.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SubscriptionsChangedObserverFailure_DoesNotStopTheBatchesAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        client.SubscriptionsChangedEvent += static (_, _) => throw new InvalidOperationException("scripted observer");

        await client.SubscribeAsync([new() { Topic = First }, new() { Topic = Second }, new() { Topic = Third }]);
        await client.UnsubscribeAsync(["synchronization/removed"]);
        await client.StartAsync(Support.CreateOptions(static options => options.MaxTopicFiltersInSubscribeUnsubscribePackets = 1));
        await Support.WaitUntilAsync(() => transport.UnsubscribeRequests.Count == 1);
        await client.StopAsync();

        await Assert.That(Support.GetSubscribedTopics(transport)).IsEqualTo($"{First},{Second},{Third}");
    }

    /// <summary>Filters that the broker refuses are reported as failures.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RefusedFilter_RaisesSynchronizingSubscriptionsFailedAsync()
    {
        using var transport = new ScriptedMqttClient
        {
            SubscribeHandler = static (options, _) => Task.FromResult(new MqttClientSubscribeResult(
                1,
                [
                    new(options.TopicFilters[0], MqttClientSubscribeResultCode.GrantedQoS2),
                    new(options.TopicFilters[1], MqttClientSubscribeResultCode.NotAuthorized),
                ],
                string.Empty,
                [])),
        };
        using var client = Support.CreateClient(transport);
        var failed = new TaskCompletionSource<ResilientProcessFailedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SynchronizingSubscriptionsFailedEvent += (_, args) => failed.TrySetResult(args);

        await client.SubscribeAsync([new() { Topic = First }, new() { Topic = Second }]);
        await client.StartAsync(Support.CreateOptions());
        var failure = await failed.Task.WaitAsync(Support.OperationTimeout);
        await client.StopAsync();

        await Assert.That(failure.Exception).IsTypeOf<MqttSubscriptionRejectedException>();
        await Assert.That(string.Join(',', failure.AddedSubscriptions)).IsEqualTo(Second);
        await Assert.That(transport.SubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Accepts a connection and resumes the session.</summary>
    /// <param name="options">The connection options.</param>
    /// <param name="cancellationToken">Cancels the connection.</param>
    /// <returns>The connection result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<MqttClientConnectResult> ResumeSessionAsync(MqttClientOptions options, CancellationToken cancellationToken) =>
        Task.FromResult(new MqttClientConnectResult { IsSessionPresent = true });
}
