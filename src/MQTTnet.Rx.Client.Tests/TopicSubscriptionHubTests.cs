// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies how topic pipelines share, order and recover broker subscriptions.</summary>
public sealed class TopicSubscriptionHubTests
{
    /// <summary>The subscribed topic.</summary>
    private const string Topic = "hub/topic";

    /// <summary>The payload of a delivered message.</summary>
    private const string Payload = "value";

    /// <summary>The number of values or requests expected from two attempts.</summary>
    private const int Two = 2;

    /// <summary>The number of requests expected from three attempts.</summary>
    private const int Three = 3;

    /// <summary>The longest time a test waits for a broker request.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a client which is emitted again keeps one subscription and one delivery per message.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ReemittedClientKeepsOneSubscriptionAsync()
    {
        using var client = new ScriptedMqttClient();
        using var clients = new TestSignal<IMqttClient>();
        var recorder = new TopicStreamRecorder<string>();
        using var subscription = clients.SubscribeToTopic(Topic).ToUtf8String().Subscribe(recorder);

        clients.OnNext(client);
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, "one"));
        clients.OnNext(client);
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, "two"));

        await Assert.That(recorder.Values).IsEquivalentTo(["one", "two"]);
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that every pipeline recovers when the shared broker request fails.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SharedSubscribeFailureIsRetriedForEveryPipelineAsync()
    {
        using var client = new ScriptedMqttClient();
        var firstRequest = new TaskCompletionSource<MqttClientSubscribeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondRequest = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = (options, _) =>
        {
            if (client.SubscribeRequests.Count == 1)
            {
                return firstRequest.Task;
            }

            secondRequest.SetResult();
            return Task.FromResult(Grant(options));
        };
        var first = new TopicStreamRecorder<string>();
        var second = new TopicStreamRecorder<string>();
        using var firstSubscription = Signal.Emit<IMqttClient>(client).SubscribeToTopic(Topic).ToUtf8String().Subscribe(first);
        using var secondSubscription = Signal.Emit<IMqttClient>(client).SubscribeToTopic(Topic).ToUtf8String().Subscribe(second);

        firstRequest.SetException(new TimeoutException("no acknowledgement"));
        await secondRequest.Task.WaitAsync(WaitLimit);
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, Payload));

        await Assert.That(await first.WaitForCountAsync(1)).IsEquivalentTo([Payload]);
        await Assert.That(await second.WaitForCountAsync(1)).IsEquivalentTo([Payload]);
    }

    /// <summary>Verifies that a new subscription waits for the pending unsubscribe request of the same topic.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ResubscribeFollowsPendingUnsubscribeAsync()
    {
        using var client = new ScriptedMqttClient();
        List<string> requests = [];
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var unsubscribing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resubscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = (options, _) =>
        {
            requests.Add("SUB");
            if (client.SubscribeRequests.Count == Two)
            {
                resubscribed.SetResult();
            }

            return Task.FromResult(Grant(options));
        };
        client.UnsubscribeHandler = async (_, _) =>
        {
            _ = unsubscribing.TrySetResult();
            await release.Task;
            requests.Add("UNSUB");
            return new(0, [], string.Empty, []);
        };
        Signal.Emit<IMqttClient>(client).SubscribeToTopic(Topic).Subscribe().Dispose();
        await unsubscribing.Task.WaitAsync(WaitLimit);

        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeToTopic(Topic).Subscribe();
        release.SetResult();
        await resubscribed.Task.WaitAsync(WaitLimit);

        await Assert.That(string.Join(' ', requests)).IsEqualTo("SUB UNSUB SUB");
    }

    /// <summary>Verifies that a refused subscription reaches an observer that does not retry.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RefusedSubscriptionReachesObserverAsync()
    {
        using var client = new ScriptedMqttClient { SubscribeHandler = static (options, _) => Task.FromResult(Refuse(options)), };
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeToTopic(Topic, retryOnError: false).Subscribe(recorder);

        var error = await recorder.WaitForErrorAsync();

        await Assert.That(error).IsTypeOf<MqttSubscriptionRejectedException>();
        await Assert.That(error.Message).Contains(nameof(MqttClientSubscribeResultCode.NotAuthorized));
        await Assert.That(client.UnsubscribeRequests.Count).IsEqualTo(0);
    }

    /// <summary>Verifies that an observer which rejects the replayed message does not keep the broker subscription alive.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ObserverFailureOnReplayReleasesSubscriptionAsync()
    {
        using var client = new ScriptedMqttClient();
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.UnsubscribeHandler = (_, _) =>
        {
            released.SetResult();
            return Task.FromResult(new MqttClientUnsubscribeResult(0, [], string.Empty, []));
        };
        var first = Signal.Emit<IMqttClient>(client).SubscribeToTopic(Topic).Subscribe();
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, "last"));
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs> { OnValue = static _ => throw new InvalidOperationException("observer failed"), };
        using var second = Signal.Emit<IMqttClient>(client).SubscribeToTopic(Topic, retryOnError: false).Subscribe(recorder);

        first.Dispose();
        await released.Task.WaitAsync(WaitLimit);

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<InvalidOperationException>();
    }

    /// <summary>Verifies that several topics use one subscription to the client sequence.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SubscribeToTopicsUsesOneSourceSubscriptionAsync()
    {
        using var client = new ScriptedMqttClient();
        var source = new OpenSource<IMqttClient>(client);
        using var subscription = source.SubscribeToTopics("hub/a", "hub/b", "hub/c").Subscribe();

        await Assert.That(source.SubscribeCount).IsEqualTo(1);
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Three);
    }

    /// <summary>Creates a result that grants every requested filter.</summary>
    /// <param name="options">The request.</param>
    /// <returns>The result.</returns>
    private static MqttClientSubscribeResult Grant(MqttClientSubscribeOptions options) =>
        new(0, options.TopicFilters.ConvertAll(static filter => new MqttClientSubscribeResultItem(filter, MqttClientSubscribeResultCode.GrantedQoS0)), string.Empty, []);

    /// <summary>Creates a result that refuses every requested filter.</summary>
    /// <param name="options">The request.</param>
    /// <returns>The result.</returns>
    private static MqttClientSubscribeResult Refuse(MqttClientSubscribeOptions options) =>
        new(0, options.TopicFilters.ConvertAll(static filter => new MqttClientSubscribeResultItem(filter, MqttClientSubscribeResultCode.NotAuthorized)), string.Empty, []);
}
