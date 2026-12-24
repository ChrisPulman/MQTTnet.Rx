// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies how a topic hub retries, restores and changes its broker subscription.</summary>
public sealed class TopicHubRecoveryTests
{
    /// <summary>The subscribed topic.</summary>
    private const string Topic = "recovery/topic";

    /// <summary>The payload of the first message.</summary>
    private const string FirstPayload = "one";

    /// <summary>The payload of the second message.</summary>
    private const string SecondPayload = "two";

    /// <summary>The number of requests after one repetition.</summary>
    private const int Two = 2;

    /// <summary>The number of requests after two repetitions.</summary>
    private const int Three = 3;

    /// <summary>The delay before the first retry.</summary>
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);

    /// <summary>The delay before the second retry.</summary>
    private static readonly TimeSpan SecondDelay = TimeSpan.FromSeconds(2);

    /// <summary>The time limit of a subscribe request.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(100);

    /// <summary>The longest time a test waits for a broker request.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>The policy of the tests, which has no jitter.</summary>
    private static readonly MqttReconnectPolicy Policy = new(FirstDelay, TimeSpan.FromMinutes(1), Two, 0, 0);

    /// <summary>Verifies that failed requests are repeated with a growing delay and stop after a success.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailedRequestsBackOffAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        var granted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = (options, _) =>
        {
            if (client.SubscribeRequests.Count < Three)
            {
                return Task.FromException<MqttClientSubscribeResult>(new MqttCommunicationException("offline"));
            }

            granted.SetResult();
            return Task.FromResult(CreateResult(options, MqttClientSubscribeResultCode.GrantedQoS0));
        };
        var recorder = new TopicStreamRecorder<string>();
        using var subscription = CreateStream(client, time, MqttQualityOfServiceLevel.AtMostOnce, true).ToUtf8String().Subscribe(recorder);

        await time.WaitForTimerAsync(FirstDelay);
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(1);
        time.Advance(FirstDelay);
        await time.WaitForTimerAsync(SecondDelay);
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Two);
        time.Advance(SecondDelay);
        await granted.Task.WaitAsync(WaitLimit);
        await SendAsync(client, FirstPayload);

        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Three);
        await Assert.That(await recorder.WaitForCountAsync(1)).IsEquivalentTo([FirstPayload]);
        await Assert.That(recorder.HasError).IsFalse();
    }

    /// <summary>Verifies that a connection without a session restores the subscription and one with a session does not.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task NewSessionRestoresSubscriptionAsync()
    {
        using var client = new ScriptedMqttClient();
        using var subscription = CreateStream(client, new(), MqttQualityOfServiceLevel.AtLeastOnce, true).Subscribe();

        await client.RaiseConnectedAsync(new() { IsSessionPresent = true });
        var requestsWithSession = client.SubscribeRequests.Count;
        await client.RaiseConnectedAsync();

        await Assert.That(requestsWithSession).IsEqualTo(1);
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Two);
        await Assert.That(client.SubscribeRequests[1].TopicFilters[0].QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.AtLeastOnce);
    }

    /// <summary>Verifies that a new connection ends the wait before the next request.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ConnectionEndsRetryDelayAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        var requested = FailOnce(client);
        using var subscription = CreateStream(client, time, MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe();
        await time.WaitForTimerAsync(FirstDelay);

        await client.RaiseConnectedAsync();
        await requested.Task.WaitAsync(WaitLimit);

        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Two);
    }

    /// <summary>Verifies that a new pipeline ends the wait before the next request.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task NewPipelineEndsRetryDelayAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        var requested = FailOnce(client);
        using var first = CreateStream(client, time, MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe();
        await time.WaitForTimerAsync(FirstDelay);

        using var second = CreateStream(client, time, MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe();
        await requested.Task.WaitAsync(WaitLimit);

        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Two);
    }

    /// <summary>Verifies that a connection during a request replaces the answer of that request.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ConnectionReplacesRequestInFlightAsync()
    {
        using var client = new ScriptedMqttClient();
        var repeated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = async (options, cancellationToken) =>
        {
            if (client.SubscribeRequests.Count == 1)
            {
                var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                await using var registration = cancellationToken.Register(cancelled.SetResult);
                await cancelled.Task;
            }
            else
            {
                repeated.SetResult();
            }

            return CreateResult(options, MqttClientSubscribeResultCode.GrantedQoS0);
        };
        using var subscription = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe();

        await client.RaiseConnectedAsync();
        await repeated.Task.WaitAsync(WaitLimit);

        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Two);
        await Assert.That(client.UnsubscribeRequests.Count).IsEqualTo(0);
    }

    /// <summary>Verifies that the last observer cancels its request and removes a subscription the broker may have made.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LastObserverCancelsRequestInFlightAsync()
    {
        using var client = new ScriptedMqttClient();
        var unsubscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = static (_, cancellationToken) =>
            Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ContinueWith<MqttClientSubscribeResult>(
                static _ => throw new MqttCommunicationException("cancelled"),
                TaskScheduler.Default);
        client.UnsubscribeHandler = (_, _) =>
        {
            unsubscribed.SetResult();
            return Task.FromResult(new MqttClientUnsubscribeResult(0, [], string.Empty, []));
        };

        CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe().Dispose();
        await unsubscribed.Task.WaitAsync(WaitLimit);

        await Assert.That(client.UnsubscribeRequests[0].TopicFilters).IsEquivalentTo([Topic]);
    }

    /// <summary>Verifies that a request without an answer ends with a timeout and is removed at the broker.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task UnansweredRequestTimesOutAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        client.SubscribeHandler = static async (options, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return CreateResult(options, MqttClientSubscribeResultCode.GrantedQoS0);
        };
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = CreateStream(client, time, MqttQualityOfServiceLevel.AtMostOnce, false).Subscribe(recorder);

        await time.WaitForTimerAsync(RequestTimeout);
        time.Advance(RequestTimeout);

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<MqttCommunicationTimedOutException>();
        await Assert.That(client.UnsubscribeRequests.Count).IsLessThanOrEqualTo(1);
    }

    /// <summary>Verifies that the client options set the time limit of a request.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ClientOptionsSetRequestTimeoutAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        _ = await client.ConnectAsync(new() { Timeout = SecondDelay });
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        client.SubscribeHandler = async (options, cancellationToken) =>
        {
            await time.WaitForTimerAsync(SecondDelay);
            time.Advance(SecondDelay);
            cancellationToken.ThrowIfCancellationRequested();
            return CreateResult(options, MqttClientSubscribeResultCode.GrantedQoS0);
        };

        using var subscription = CreateStream(client, time, MqttQualityOfServiceLevel.AtMostOnce, false).Subscribe(recorder);

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<MqttCommunicationTimedOutException>();
    }

    /// <summary>Verifies that a failed unsubscribe request does not block the topic.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailedUnsubscribeIsIgnoredAsync()
    {
        using var client = new ScriptedMqttClient { UnsubscribeHandler = static (_, _) => throw new MqttClientNotConnectedException(), };
        CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe().Dispose();
        var recorder = new TopicStreamRecorder<string>();
        using var subscription = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).ToUtf8String().Subscribe(recorder);

        await SendAsync(client, FirstPayload);

        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Two);
        await Assert.That(recorder.Values).IsEquivalentTo([FirstPayload]);
    }

    /// <summary>Verifies that events between the last observer and the end of the hub have no effect.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ReleasedHubIgnoresLateEventsAsync()
    {
        using var client = new ScriptedMqttClient();
        var release = new TaskCompletionSource<MqttClientUnsubscribeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.UnsubscribeHandler = (_, _) => release.Task;
        var recorder = new TopicStreamRecorder<string>();
        CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).ToUtf8String().Subscribe(recorder).Dispose();

        await SendAsync(client, FirstPayload);
        await client.RaiseConnectedAsync();
        release.SetResult(new(0, [], string.Empty, []));

        await Assert.That(recorder.Values).IsEmpty();
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that the highest quality of service of all pipelines is requested.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task HighestQualityOfServiceWinsAsync()
    {
        using var client = new ScriptedMqttClient { SubscribeHandler = static (options, _) => Task.FromResult(CreateResult(options, MqttClientSubscribeResultCode.GrantedQoS2)), };
        using var low = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe();
        using var high = CreateStream(client, new(), MqttQualityOfServiceLevel.ExactlyOnce, true).Subscribe();
        using var middle = CreateStream(client, new(), MqttQualityOfServiceLevel.AtLeastOnce, true).Subscribe();

        await Assert.That(client.SubscribeRequests.ConvertAll(static request => request.TopicFilters[0].QualityOfServiceLevel))
            .IsEquivalentTo([MqttQualityOfServiceLevel.AtMostOnce, MqttQualityOfServiceLevel.ExactlyOnce]);
    }

    /// <summary>Verifies that a refused upgrade ends only the pipeline that asked for it.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RefusedUpgradeKeepsOtherPipelinesAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SubscribeHandler = (options, _) => Task.FromResult(CreateResult(
            options,
            client.SubscribeRequests.Count == 1 ? MqttClientSubscribeResultCode.GrantedQoS0 : MqttClientSubscribeResultCode.QuotaExceeded));
        var low = new TopicStreamRecorder<string>();
        var high = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        var lowSubscription = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, false).ToUtf8String().Subscribe(low);
        using var highSubscription = CreateStream(client, new(), MqttQualityOfServiceLevel.ExactlyOnce, false).Subscribe(high);

        var error = await high.WaitForErrorAsync();
        await SendAsync(client, FirstPayload);
        lowSubscription.Dispose();

        await Assert.That(error).IsTypeOf<MqttSubscriptionRejectedException>();
        await Assert.That(low.Values).IsEquivalentTo([FirstPayload]);
        await Assert.That(low.HasError).IsFalse();
        await Assert.That(client.UnsubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that different options for the same topic are reported instead of being ignored.</summary>
    /// <param name="noLocal">Whether the second pipeline sets NoLocal.</param>
    /// <param name="retainAsPublished">Whether the second pipeline sets RetainAsPublished.</param>
    /// <param name="retainHandling">The retain handling of the second pipeline.</param>
    /// <param name="identifier">The subscription identifier of the second pipeline.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(true, false, MqttRetainHandling.SendAtSubscribe, 0U)]
    [Arguments(false, true, MqttRetainHandling.SendAtSubscribe, 0U)]
    [Arguments(false, false, MqttRetainHandling.DoNotSendOnSubscribe, 0U)]
    [Arguments(false, false, MqttRetainHandling.SendAtSubscribe, 1U)]
    public async Task ConflictingOptionsAreReportedAsync(bool noLocal, bool retainAsPublished, MqttRetainHandling retainHandling, uint identifier)
    {
        using var client = new ScriptedMqttClient();
        var first = new TopicStreamRecorder<string>();
        var second = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var firstSubscription = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).ToUtf8String().Subscribe(first);
        var options = new MqttClientSubscribeOptions
        {
            SubscriptionIdentifier = identifier,
            TopicFilters = [new() { Topic = Topic, NoLocal = noLocal, RetainAsPublished = retainAsPublished, RetainHandling = retainHandling }],
        };

        using var secondSubscription = Signal.Emit<IMqttClient>(client).SubscribeToTopics(options).Subscribe(second);
        await SendAsync(client, FirstPayload);

        await Assert.That(await second.WaitForErrorAsync()).IsTypeOf<InvalidOperationException>();
        await Assert.That(first.Values).IsEquivalentTo([FirstPayload]);
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that an observer which fails to handle an error does not stop the other pipelines.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailingErrorHandlerKeepsHubAliveAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        var firstRequest = new TaskCompletionSource<MqttClientSubscribeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var repeated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = (options, _) =>
        {
            if (client.SubscribeRequests.Count == 1)
            {
                return firstRequest.Task;
            }

            repeated.SetResult();
            return Task.FromResult(CreateResult(options, MqttClientSubscribeResultCode.GrantedQoS0));
        };
        using var retrying = CreateStream(client, time, MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe();
        using var failing = TestObservableExtensions.Subscribe(CreateStream(client, time, MqttQualityOfServiceLevel.AtMostOnce, false), static _ => { });

        firstRequest.SetException(new MqttCommunicationException("offline"));
        await time.WaitForTimerAsync(FirstDelay);
        time.Advance(FirstDelay);
        await repeated.Task.WaitAsync(WaitLimit);

        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Two);
    }

    /// <summary>Verifies that messages of other topics are not delivered and that a late observer first gets the last message.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LateObserverReceivesLastMatchingMessageAsync()
    {
        using var client = new ScriptedMqttClient();
        var recorder = new TopicStreamRecorder<string>();
        using var first = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe();
        await SendAsync(client, FirstPayload);
        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs("recovery/other", "other"));

        using var second = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).ToUtf8String().Subscribe(recorder);
        await SendAsync(client, SecondPayload);

        await Assert.That(string.Join(' ', recorder.Values)).IsEqualTo("one two");
    }

    /// <summary>Verifies that a new observer does not get a message that arrived before the last observer left.</summary>
    /// <param name="isUnsubscribing">Whether the UNSUBSCRIBE request is still pending when the new observer arrives.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task NewObserverDoesNotReceiveOldMessageAsync(bool isUnsubscribing)
    {
        using var client = new ScriptedMqttClient();
        var release = new TaskCompletionSource<MqttClientUnsubscribeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (isUnsubscribing)
        {
            client.UnsubscribeHandler = (_, _) => release.Task;
        }

        var recorder = new TopicStreamRecorder<string>();
        var first = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).Subscribe();
        await SendAsync(client, FirstPayload);
        first.Dispose();
        await SendAsync(client, FirstPayload);

        using var second = CreateStream(client, new(), MqttQualityOfServiceLevel.AtMostOnce, true).ToUtf8String().Subscribe(recorder);
        await SendAsync(client, SecondPayload);
        release.SetResult(new(0, [], string.Empty, []));

        await Assert.That(string.Join(' ', recorder.Values)).IsEqualTo(SecondPayload);
    }

    /// <summary>Creates a pipeline with a controlled clock.</summary>
    /// <param name="client">The client.</param>
    /// <param name="time">The clock.</param>
    /// <param name="qos">The requested quality of service.</param>
    /// <param name="retryOnError">Whether the pipeline retries.</param>
    /// <returns>The message stream.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static IObservable<MqttApplicationMessageReceivedEventArgs> CreateStream(
        IMqttClient client,
        SubscriptionTestTimeProvider time,
        MqttQualityOfServiceLevel qos,
        bool retryOnError) =>
        TopicSubscriptionStream.Create(new OpenSource<IMqttClient>(client), [TopicSubscriptionRequest.Create(Topic, qos)], retryOnError, new(Policy, time));

    /// <summary>Lets the first request fail and signals the second one.</summary>
    /// <param name="client">The client.</param>
    /// <returns>The signal that completes with the second request.</returns>
    private static TaskCompletionSource FailOnce(ScriptedMqttClient client)
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = (options, _) =>
        {
            if (client.SubscribeRequests.Count == 1)
            {
                throw new MqttClientNotConnectedException();
            }

            requested.SetResult();
            return Task.FromResult(CreateResult(options, MqttClientSubscribeResultCode.GrantedQoS0));
        };
        return requested;
    }

    /// <summary>Delivers a message to the client.</summary>
    /// <param name="client">The client.</param>
    /// <param name="payload">The payload.</param>
    /// <returns>A task that completes with the delivery.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static Task SendAsync(ScriptedMqttClient client, string payload) =>
        client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, payload));

    /// <summary>Creates a result with one code for every filter.</summary>
    /// <param name="options">The request.</param>
    /// <param name="code">The result code.</param>
    /// <returns>The result.</returns>
    private static MqttClientSubscribeResult CreateResult(MqttClientSubscribeOptions options, MqttClientSubscribeResultCode code) =>
        new(0, options.TopicFilters.ConvertAll(filter => new MqttClientSubscribeResultItem(filter, code)), string.Empty, []);
}
