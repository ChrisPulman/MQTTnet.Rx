// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies how topic pipelines follow their client sequence.</summary>
public sealed class TopicSubscriptionPipelineTests
{
    /// <summary>The subscribed topic.</summary>
    private const string Topic = "pipeline/topic";

    /// <summary>The second subscribed topic.</summary>
    private const string OtherTopic = "pipeline/other";

    /// <summary>The text of a source error.</summary>
    private const string ErrorText = "source";

    /// <summary>The payload of a message.</summary>
    private const string Payload = "value";

    /// <summary>The number of subscriptions or requests after one repetition.</summary>
    private const int Two = 2;

    /// <summary>The delay before the first retry.</summary>
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);

    /// <summary>The longest time a test waits for a condition.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>The policy of the tests, which has no jitter.</summary>
    private static readonly MqttReconnectPolicy Policy = new(FirstDelay, TimeSpan.FromMinutes(1), Two, 0, 0);

    /// <summary>Verifies that a client sequence without clients completes the pipeline.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EmptyClientSequenceCompletesAsync()
    {
        using var clients = new TestSignal<IMqttClient>();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = CreateStream(clients, new(), true, Topic).Subscribe(recorder);

        clients.OnCompleted();

        await recorder.WaitForCompletionAsync();
    }

    /// <summary>Verifies that no topics give an empty sequence without using the clients.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task NoTopicsCompleteWithoutClientsAsync()
    {
        using var client = new ScriptedMqttClient();
        var source = new OpenSource<IMqttClient>(client);
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = source.SubscribeToTopics([]).Subscribe(recorder);

        await recorder.WaitForCompletionAsync();
        await Assert.That(source.SubscribeCount).IsEqualTo(0);
    }

    /// <summary>Verifies that a source error is forwarded and releases the topic when the pipeline does not retry.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SourceErrorIsForwardedAsync()
    {
        using var client = new ScriptedMqttClient();
        using var clients = new TestSignal<IMqttClient>();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = CreateStream(clients, new(), false, Topic).Subscribe(recorder);
        clients.OnNext(client);

        clients.OnError(new InvalidOperationException(ErrorText));

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<InvalidOperationException>();
        await Assert.That(client.UnsubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that a client sequence which starts again does not repeat a delivered message.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RestartedSourceDoesNotRepeatLastMessageAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        var restarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IObserver<IMqttClient>? source = null;
        var clients = new ScriptedObservable<IMqttClient>((attempt, observer) =>
        {
            source = observer;
            observer.OnNext(client);
            if (attempt == Two)
            {
                restarted.SetResult();
            }

            return EmptyDisposable.Instance;
        });
        var recorder = new TopicStreamRecorder<string>();
        using var other = CreateStream(new OpenSource<IMqttClient>(client), time, true, Topic).Subscribe();
        using var subscription = CreateStream(clients, time, true, Topic).ToUtf8String().Subscribe(recorder);
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, Payload));

        source!.OnError(new InvalidOperationException(ErrorText));
        await time.WaitForTimerAsync(FirstDelay);
        time.Advance(FirstDelay);
        await restarted.Task.WaitAsync(WaitLimit);

        await Assert.That(recorder.Values).IsEquivalentTo([Payload]);
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that a client sequence which starts again does not repeat the last message of any topic.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RestartedSourceDoesNotRepeatMessagesOfSeveralTopicsAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        var restarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IObserver<IMqttClient>? source = null;
        var clients = new ScriptedObservable<IMqttClient>((attempt, observer) =>
        {
            source = observer;
            observer.OnNext(client);
            if (attempt == Two)
            {
                restarted.SetResult();
            }

            return EmptyDisposable.Instance;
        });
        var recorder = new TopicStreamRecorder<string>();
        using var other = CreateStream(new OpenSource<IMqttClient>(client), time, true, Topic, OtherTopic).Subscribe();
        using var subscription = CreateStream(clients, time, true, Topic, OtherTopic).ToUtf8String().Subscribe(recorder);
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, Topic));
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(OtherTopic, OtherTopic));

        source!.OnError(new InvalidOperationException(ErrorText));
        await time.WaitForTimerAsync(FirstDelay);
        time.Advance(FirstDelay);
        await restarted.Task.WaitAsync(WaitLimit);

        await Assert.That(recorder.Values).IsEquivalentTo([Topic, OtherTopic]);
    }

    /// <summary>Verifies that a message is not lost when the client sequence fails while the pipeline joins a topic.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailureDuringTheSubscriptionKeepsLastMessageAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        var restarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IObserver<IMqttClient>? source = null;
        var clients = new ScriptedObservable<IMqttClient>((attempt, observer) =>
        {
            source = observer;
            observer.OnNext(client);
            if (attempt == Two)
            {
                restarted.SetResult();
            }

            return EmptyDisposable.Instance;
        });
        var recorder = new TopicStreamRecorder<string>();
        using var other = CreateStream(new OpenSource<IMqttClient>(client), time, true, Topic).Subscribe();
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, Payload));
        client.SubscribeHandler = (options, _) =>
        {
            client.SubscribeHandler = null;
            source!.OnError(new InvalidOperationException(ErrorText));
            return Task.FromResult(new MqttClientSubscribeResult(0, [new(options.TopicFilters[0], MqttClientSubscribeResultCode.GrantedQoS1)], string.Empty, []));
        };
        var requests = TopicSubscriptionRequest.CreateMany([Topic], MqttQualityOfServiceLevel.AtLeastOnce);
        using var subscription = TopicSubscriptionStream.Create(clients, requests, true, new(Policy, time))
            .ToUtf8String().Subscribe(recorder);
        await time.WaitForTimerAsync(FirstDelay);
        time.Advance(FirstDelay);
        await restarted.Task.WaitAsync(WaitLimit);

        await Assert.That(recorder.Values).IsEquivalentTo([Payload]);
    }

    /// <summary>Verifies that a pipeline which ended at its first topic does not request the others.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EndedPipelineRequestsNoFurtherTopicsAsync()
    {
        using var client = new ScriptedMqttClient { SubscribeHandler = static (_, _) => throw new InvalidOperationException("request"), };
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = CreateStream(new OpenSource<IMqttClient>(client), new(), false, Topic, OtherTopic).Subscribe(recorder);

        _ = await recorder.WaitForErrorAsync();

        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that a disposed pipeline ignores every notification.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DisposedPipelineIgnoresNotificationsAsync()
    {
        using var client = new ScriptedMqttClient();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        var pipeline = new TopicSubscriptionPipeline<IMqttClient>(
            [TopicSubscriptionRequest.Create(Topic, MqttQualityOfServiceLevel.AtMostOnce)],
            false,
            new(Policy, TimeProvider.System),
            TopicHubRegistry.For,
            long.MinValue,
            recorder);
        pipeline.Start(new OpenSource<IMqttClient>(client));
        pipeline.Dispose();
        pipeline.Dispose();

        pipeline.OnNext(client);
        pipeline.OnMessage(TestDataHelpers.CreateMessageReceivedArgs(Topic, Payload));
        pipeline.OnError(new InvalidOperationException("late"));
        pipeline.OnCompleted();

        await Assert.That(recorder.Values).IsEmpty();
        await Assert.That(recorder.HasError).IsFalse();
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that a completed client sequence keeps the topics of its clients.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task CompletedSourceKeepsItsClientsAsync()
    {
        using var client = new ScriptedMqttClient();
        using var clients = new TestSignal<IMqttClient>();
        var recorder = new TopicStreamRecorder<string>();
        using var subscription = CreateStream(clients, new(), true, Topic).ToUtf8String().Subscribe(recorder);
        clients.OnNext(client);

        clients.OnCompleted();
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, Payload));

        await Assert.That(recorder.Values).IsEquivalentTo([Payload]);
    }

    /// <summary>Verifies that a resilient client keeps its topics when its message source ends.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ResilientMessageSourceEndIsIgnoredAsync()
    {
        using var client = Substitute.For<IResilientMqttClient>();
        using var failed = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        using var completed = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        _ = client.ApplicationMessageReceived.Returns(failed, completed);
        var recorder = new TopicStreamRecorder<string>();
        using var subscription = new OpenSource<IResilientMqttClient>(client).SubscribeToTopics(Topic, OtherTopic).ToUtf8String().Subscribe(recorder);

        failed.OnNext(TestDataHelpers.CreateMessageReceivedArgs(Topic, Payload));
        failed.OnError(new InvalidOperationException(ErrorText));
        completed.OnCompleted();

        await Assert.That(recorder.Values).IsEquivalentTo([Payload]);
        await Assert.That(recorder.HasError).IsFalse();
    }

    /// <summary>Verifies that a client which cannot be observed reports its failure.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task UnobservableClientReportsFailureAsync()
    {
        using var client = Substitute.For<IResilientMqttClient>();
        _ = client.ApplicationMessageReceived.Returns(static _ => throw new ObjectDisposedException(nameof(client)));
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = new OpenSource<IResilientMqttClient>(client).SubscribeToTopic(Topic, retryOnError: false).Subscribe(recorder);

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<ObjectDisposedException>();
    }

    /// <summary>Verifies that a retry needs an observer.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RetryNeedsObserverAsync()
    {
        using var source = new TestSignal<int>();
        var retry = new BackoffRetryObservable<int>(source, RetrySchedule.Default, static _ => { });

        await Assert.That(() => retry.Subscribe(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Verifies that the delay starts again after a value and that a disposed retry stays silent.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RetryDelayStartsAgainAfterValueAsync()
    {
        var time = new SubscriptionTestTimeProvider();
        var errors = 0;
        IObserver<int>? current = null;
        var source = new ScriptedObservable<int>((_, observer) =>
        {
            current = observer;
            return EmptyDisposable.Instance;
        });
        var recorder = new TopicStreamRecorder<int>();
        var subscription = new BackoffRetryObservable<int>(source, new(Policy, time), _ => errors++).Subscribe(recorder);

        for (var attempt = 0; attempt < Two; attempt++)
        {
            current!.OnNext(attempt);
            current.OnError(new InvalidOperationException(ErrorText));
            await time.WaitForTimerAsync(FirstDelay);
            time.Advance(FirstDelay);
            await WaitUntilAsync(() => source.SubscribeCount > errors);
        }

        subscription.Dispose();
        current!.OnNext(1);
        current.OnCompleted();
        current.OnError(new InvalidOperationException("late"));

        await Assert.That(recorder.Values).IsEquivalentTo([0, 1]);
        await Assert.That(errors).IsEqualTo(Two);
    }

    /// <summary>Verifies that a disposed retry does not subscribe again.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DisposedRetryDoesNotSubscribeAgainAsync()
    {
        var time = new SubscriptionTestTimeProvider();
        var source = new ScriptedObservable<int>(static (_, observer) =>
        {
            observer.OnError(new InvalidOperationException(ErrorText));
            return EmptyDisposable.Instance;
        });
        var subscription = new BackoffRetryObservable<int>(source, new(Policy, time), static _ => { }).Subscribe(new TopicStreamRecorder<int>());
        await time.WaitForTimerAsync(FirstDelay);

        subscription.Dispose();
        await WaitUntilAsync(() => time.ActiveTimerCount == 0);

        await Assert.That(source.SubscribeCount).IsEqualTo(1);
    }

    /// <summary>Waits until a condition holds.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns>A task that completes when the condition holds.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var limit = new CancellationTokenSource(WaitLimit);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1));
        while (!condition())
        {
            _ = await timer.WaitForNextTickAsync(limit.Token);
        }
    }

    /// <summary>Creates a pipeline with a controlled clock.</summary>
    /// <param name="clients">The client sequence.</param>
    /// <param name="time">The clock.</param>
    /// <param name="retryOnError">Whether the pipeline retries.</param>
    /// <param name="topics">The topics.</param>
    /// <returns>The message stream.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static IObservable<MqttApplicationMessageReceivedEventArgs> CreateStream(
        IObservable<IMqttClient> clients,
        SubscriptionTestTimeProvider time,
        bool retryOnError,
        params string[] topics) =>
        TopicSubscriptionStream.Create(clients, TopicSubscriptionRequest.CreateMany(topics, MqttQualityOfServiceLevel.AtMostOnce), retryOnError, new(Policy, time));
}
