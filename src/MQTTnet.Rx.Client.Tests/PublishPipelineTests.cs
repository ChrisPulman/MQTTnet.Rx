// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Async;
using ResultChannel = System.Threading.Channels.Channel;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that every message is published once and in order.</summary>
public sealed class PublishPipelineTests
{
    /// <summary>The first topic.</summary>
    private const string FirstTopic = "pipeline/first";

    /// <summary>The second topic.</summary>
    private const string SecondTopic = "pipeline/second";

    /// <summary>The third topic.</summary>
    private const string ThirdTopic = "pipeline/third";

    /// <summary>The error of a message that cannot be created.</summary>
    private const string InvalidMessage = "The message is invalid.";

    /// <summary>The payload of every message.</summary>
    private const string Payload = "payload";

    /// <summary>The limit used for messages in flight.</summary>
    private const int Limit = 2;

    /// <summary>The number of times a connected client may fail to publish a message.</summary>
    private const int MaximumAttempts = 3;

    /// <summary>The size of a payload that a socket cannot take at once, in bytes.</summary>
    private const int LargePayloadSize = 1024 * 1024;

    /// <summary>The upper limit of the first delay between two attempts, in milliseconds.</summary>
    private const int LongestFirstDelayMilliseconds = 150;

    /// <summary>The longest time to wait for a result.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(15);

    /// <summary>The payload of the binary messages.</summary>
    private static readonly byte[] BinaryPayload = [1];

    /// <summary>The topics in the order of their messages.</summary>
    private static readonly string[] Topics = [FirstTopic, SecondTopic, ThirdTopic];

    /// <summary>Verifies that disposal does not cut a packet that is being sent.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task DisposalCompletesAStartedMessageAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        await using var probe = await broker.SubscribeProbeAsync(FirstTopic);
        await probe.SubscriptionReady.WaitAsync(OperationTimeout);
        var large = new MqttApplicationMessageBuilder().WithTopic(FirstTopic).WithPayload(new byte[LargePayloadSize]).Build();
        var small = new MqttApplicationMessageBuilder()
            .WithTopic(SecondTopic)
            .WithPayload(Payload)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

        broker.Bridge.PublishMany(Signal.Emit(large)).Subscribe(static _ => { }).Dispose();
        var result = await broker.BridgeClient.PublishAsync(small).WaitAsync(OperationTimeout);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That((await probe.MessageReceived.WaitAsync(OperationTimeout)).Payload.Length).IsEqualTo(LargePayloadSize);
    }

    /// <summary>Verifies that messages wait for the first client and are not repeated for later clients.</summary>
    /// <param name="kind">The operation to verify.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("many")]
    [Arguments("many-async")]
    [Arguments("complete")]
    [Arguments("complete-async")]
    [Arguments("text")]
    [Arguments("text-async")]
    [Arguments("text-builder-async")]
    [Arguments("bytes")]
    [Arguments("bytes-async")]
    [Arguments("bytes-builder-async")]
    public async Task RawMessagesArePublishedOnceAsync(string kind)
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        using var clients = new TestSignal<IMqttClient>();
        using var topics = new TestSignal<string>();
        var results = ResultChannel.CreateUnbounded<MqttClientPublishResult>();
        using var subscription = PublishRaw(kind, clients, topics).Subscribe(result => results.Writer.TryWrite(result));

        topics.OnNext(FirstTopic);
        topics.OnNext(SecondTopic);
        clients.OnNext(client);
        _ = await ReadAsync(results);
        _ = await ReadAsync(results);
        clients.OnNext(client);
        clients.OnNext(client);
        topics.OnNext(ThirdTopic);
        _ = await ReadAsync(results);

        await Assert.That(client.PublishedMessages.ConvertAll(static message => message.Topic)).IsEquivalentTo(Topics);
    }

    /// <summary>Verifies that messages are queued once in a resilient client.</summary>
    /// <param name="kind">The operation to verify.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("complete")]
    [Arguments("complete-async")]
    [Arguments("text")]
    [Arguments("text-async")]
    [Arguments("bytes")]
    [Arguments("bytes-async")]
    public async Task ResilientMessagesAreQueuedOnceAsync(string kind)
    {
        using var client = Substitute.For<IResilientMqttClient>();
        using var processed = new TestSignal<ApplicationMessageProcessedEventArgs>();
        var queued = ResultChannel.CreateUnbounded<string>();
        _ = client.ApplicationMessageProcessed.Returns(processed);
        _ = client.EnqueueAsync(Arg.Any<MqttApplicationMessage>())
            .Returns(call => queued.Writer.WriteAsync(call.Arg<MqttApplicationMessage>().Topic).AsTask());
        using var clients = new TestSignal<IResilientMqttClient>();
        using var topics = new TestSignal<string>();
        using var subscription = PublishResilient(kind, clients, topics).Subscribe(static _ => { });

        topics.OnNext(FirstTopic);
        topics.OnNext(SecondTopic);
        clients.OnNext(client);
        List<string> topicsInOrder = [await ReadAsync(queued), await ReadAsync(queued)];
        clients.OnNext(client);
        topics.OnNext(ThirdTopic);
        topicsInOrder.Add(await ReadAsync(queued));

        await Assert.That(topicsInOrder).IsEquivalentTo(Topics);
    }

    /// <summary>Verifies that the limit for messages in flight holds later messages back.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LimitHoldsMessagesBackAsync(bool asynchronous)
    {
        var started = ResultChannel.CreateUnbounded<TaskCompletionSource<MqttClientPublishResult>>();
        using var client = new ScriptedMqttClient { PublishHandler = (_, _) => StartPublish(started) };
        client.SetConnected(true);
        var clients = Signal.Emit<IMqttClient>(client);
        var messages = Signal.FromEnumerable(CreateMessages());
        var results = asynchronous
            ? ReactiveClientOperations.PublishMany(clients.ToAsyncSource(), messages.ToAsyncSource(), Limit).ToObservable()
            : ReactiveClientOperations.PublishMany(clients, messages, Limit);

        var completed = results.CollectAsync(OperationTimeout);
        var first = await ReadAsync(started);
        var second = await ReadAsync(started);
        await Assert.That(client.PublishedMessages).Count().IsEqualTo(Limit);
        second.SetResult(CreateResult());
        var third = await ReadAsync(started);
        first.SetResult(CreateResult());
        third.SetResult(CreateResult());

        await Assert.That(await completed).Count().IsEqualTo(Topics.Length);
    }

    /// <summary>Verifies that the Receive Maximum of the broker limits the messages in flight.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ReceiveMaximumLimitsTheMessagesInFlightAsync()
    {
        var started = ResultChannel.CreateUnbounded<TaskCompletionSource<MqttClientPublishResult>>();
        using var client = new ScriptedMqttClient { PublishHandler = (_, _) => StartPublish(started) };
        client.ConnectHandler = async (_, _) =>
        {
            var result = new MqttClientConnectResult { ReceiveMaximum = 1 };
            await client.RaiseConnectedAsync(result);
            return result;
        };
        var options = new MqttClientOptionsBuilder().WithTcpServer("localhost").Build();

        var completed = Signal.Emit<IMqttClient>(client).WithClientOptions(options)
            .PublishMany(Signal.FromEnumerable(CreateMessages())).CollectAsync(OperationTimeout);
        for (var published = 1; published <= Topics.Length; published++)
        {
            var current = await ReadAsync(started);
            await Assert.That(client.PublishedMessages).Count().IsEqualTo(published);
            current.SetResult(CreateResult());
        }

        await Assert.That(await completed).Count().IsEqualTo(Topics.Length);
    }

    /// <summary>Verifies that the limit of a new connection applies before the handlers of that connection run.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ReceiveMaximumChangesWithTheConnectionAsync()
    {
        using var client = new ScriptedMqttClient();
        ushort limit = 1;
        client.ConnectHandler = async (_, _) =>
        {
            var result = new MqttClientConnectResult { ReceiveMaximum = limit };
            await client.RaiseConnectedAsync(result);
            return result;
        };
        var options = new MqttClientOptionsBuilder().WithTcpServer("localhost").Build();
        _ = await client.Connect(options).FirstAsync(OperationTimeout);
        var limits = new List<int> { MqttClientConnector.GetReceiveMaximum(client) };
        using var subscription = client.Connected().Subscribe(_ => limits.Add(MqttClientConnector.GetReceiveMaximum(client)));

        limit++;
        client.SetConnected(false);
        _ = await client.Connect(options).FirstAsync(OperationTimeout);

        await Assert.That(limits).IsEquivalentTo([1, limit]);
    }

    /// <summary>Verifies that a message that fails with its connection is published in order after the reconnect.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MessagesAreKeptWhileTheClientIsOfflineAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient { PublishHandler = static (_, _) => throw new MqttClientNotConnectedException() };
        using var clients = new TestSignal<IMqttClient>();
        using var messages = new TestSignal<Func<MqttApplicationMessage>>();
        var results = ResultChannel.CreateUnbounded<MqttClientPublishResult>();
        using var subscription = PublishPipeline.PublishWithRetry(clients, messages, clock)
            .Subscribe(result => results.Writer.TryWrite(result));

        clients.OnNext(client);
        messages.OnNext(static () => CreateMessage(FirstTopic));
        messages.OnNext(static () => CreateMessage(SecondTopic));
        for (var retry = 0; retry < MaximumAttempts; retry++)
        {
            clock.Advance(await clock.NextTimerAsync(OperationTimeout, OperationTimeout));
        }

        var failures = client.PublishedMessages.Count;
        await Assert.That(failures).IsEqualTo(MaximumAttempts + Limit);
        await Assert.That(client.PublishedMessages.TrueForAll(static message => message.Topic == FirstTopic)).IsTrue();
        client.PublishHandler = null;
        client.SetConnected(true);
        clients.OnNext(client);
        _ = await ReadAsync(results);
        _ = await ReadAsync(results);

        await Assert.That(client.PublishedMessages[failures].Topic).IsEqualTo(FirstTopic);
        await Assert.That(client.PublishedMessages[^1].Topic).IsEqualTo(SecondTopic);
        await Assert.That(client.PublishedMessages).Count().IsEqualTo(failures + Limit);
    }

    /// <summary>Verifies that a failure of an old connection is repeated at once through the new client.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task FailureOfAnOldClientIsRepeatedAtOnceAsync()
    {
        var clock = new SteppedTimeProvider();
        var started = ResultChannel.CreateUnbounded<TaskCompletionSource<MqttClientPublishResult>>();
        using var old = new ScriptedMqttClient { PublishHandler = (_, _) => StartPublish(started) };
        using var current = new ScriptedMqttClient();
        using var clients = new TestSignal<IMqttClient>();
        var messages = Signal.Emit<Func<MqttApplicationMessage>>(static () => CreateMessage(FirstTopic));
        var result = PublishPipeline.PublishWithRetry(clients, messages, clock).FirstAsync(OperationTimeout);

        clients.OnNext(old);
        var publishing = await ReadAsync(started);
        clients.OnNext(current);
        publishing.SetException(new MqttCommunicationException("The connection was lost."));

        await Assert.That((await result).ReasonCode).IsEqualTo(MqttClientPublishReasonCode.Success);
        await Assert.That(current.PublishedMessages).Count().IsEqualTo(1);
        await Assert.That(clock.ActiveTimerCount).IsZero();
    }

    /// <summary>Verifies that a message that cannot be published yields a failed result and does not stop later ones.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ImpossibleMessageYieldsAFailedResultAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        var attempts = 0;

        MqttApplicationMessage Fail()
        {
            attempts++;
            throw new InvalidOperationException(InvalidMessage);
        }

        var results = ResultChannel.CreateUnbounded<MqttClientPublishResult>();
        using var subscription = PublishPipeline
            .PublishWithRetry(Signal.Emit<IMqttClient>(client), Signal.FromEnumerable<Func<MqttApplicationMessage>>([Fail, static () => CreateMessage(SecondTopic)]), clock)
            .Subscribe(result => results.Writer.TryWrite(result));
        clock.Advance(await clock.NextTimerAsync(OperationTimeout, OperationTimeout));
        var failed = await ReadAsync(results);
        var published = await ReadAsync(results);

        await Assert.That(attempts).IsEqualTo(MaximumAttempts);
        await Assert.That(failed.ReasonCode).IsEqualTo(MqttClientPublishReasonCode.UnspecifiedError);
        await Assert.That(failed.ReasonString).IsEqualTo(InvalidMessage);
        await Assert.That(published.ReasonCode).IsEqualTo(MqttClientPublishReasonCode.Success);
    }

    /// <summary>Verifies that a published message ends the growth of the delays, so that rare failures do not slow the pipeline down.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task PublishedMessageResetsTheRetryDelayAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        using var messages = new TestSignal<Func<MqttApplicationMessage>>();
        var results = ResultChannel.CreateUnbounded<MqttClientPublishResult>();
        using var subscription = PublishPipeline.PublishWithRetry(Signal.Emit<IMqttClient>(client), messages, clock)
            .Subscribe(result => results.Writer.TryWrite(result));
        List<TimeSpan> delays = [];

        for (var round = 0; round < MaximumAttempts; round++)
        {
            messages.OnNext(static () => throw new InvalidOperationException(InvalidMessage));
            delays.Add(await clock.NextTimerAsync(OperationTimeout, OperationTimeout));
            clock.Advance(delays[^1]);
            _ = await ReadAsync(results);
            messages.OnNext(static () => CreateMessage(FirstTopic));
            _ = await ReadAsync(results);
        }

        await Assert.That(delays.TrueForAll(static delay => delay < TimeSpan.FromMilliseconds(LongestFirstDelayMilliseconds))).IsTrue();
    }

    /// <summary>Verifies that a message a started resilient client rejects is reported as processed with an error.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RejectedResilientMessageIsReportedAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = Substitute.For<IResilientMqttClient>();
        _ = client.IsStarted.Returns(true);
        _ = client.ApplicationMessageProcessed.Returns(Signal.Empty<ApplicationMessageProcessedEventArgs>());
        _ = client.EnqueueAsync(Arg.Any<MqttApplicationMessage>()).Returns(Task.FromException(new InvalidOperationException("rejected")));
        var messages = Signal.Emit<Func<MqttApplicationMessage>>(static () => CreateMessage(FirstTopic));

        var result = PublishPipeline.EnqueueWithRetry(Signal.Emit(client), messages, clock).FirstAsync(OperationTimeout);
        clock.Advance(await clock.NextTimerAsync(OperationTimeout, OperationTimeout));

        await Assert.That((await result).Exception).IsTypeOf<InvalidOperationException>();
        await Assert.That((await result).ApplicationMessage.ApplicationMessage!.Topic).IsEqualTo(FirstTopic);
    }

    /// <summary>Verifies when the sequence completes.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SequenceCompletesWhenNothingIsLeftAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        using var endless = new TestSignal<IMqttClient>();
        using var endlessMessages = new TestSignal<MqttApplicationMessage>();
        var clients = Signal.Emit<IMqttClient>(client);

        var published = await clients.PublishMany(Signal.FromEnumerable(CreateMessages())).CollectAsync(OperationTimeout);
        var withoutClient = await Signal.Empty<IMqttClient>().PublishMany(endlessMessages).CollectAsync(OperationTimeout);
        var withoutMessage = await endless.PublishMany(Signal.Empty<MqttApplicationMessage>()).CollectAsync(OperationTimeout);

        await Assert.That(published).Count().IsEqualTo(Topics.Length);
        await Assert.That(withoutClient).IsEmpty();
        await Assert.That(withoutMessage).IsEmpty();
    }

    /// <summary>Verifies that failures of the sources and of the observer end the sequence once.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task FailureEndsTheSequenceOnceAsync()
    {
        var failure = new InvalidOperationException("failed");
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        using var clients = new TestSignal<IMqttClient>();
        using var messages = new TestSignal<MqttApplicationMessage>();
        var failures = new List<Exception>();
        using var rejecting = clients.PublishMany(messages)
            .Subscribe(new ThrowingObserver(failures.Add));

        await Assert.That(async () => await Signal.Fail<IMqttClient>(failure).PublishMany(messages).CollectAsync(OperationTimeout))
            .Throws<InvalidOperationException>();
        await Assert.That(async () => await clients.PublishMany(Signal.Fail<MqttApplicationMessage>(failure)).CollectAsync(OperationTimeout))
            .Throws<InvalidOperationException>();
        clients.OnNext(client);
        messages.OnNext(CreateMessage(FirstTopic));
        messages.OnNext(CreateMessage(SecondTopic));

        await Assert.That(failures).Count().IsEqualTo(1);
        await Assert.That(client.PublishedMessages).Count().IsEqualTo(1);
    }

    /// <summary>Verifies the argument checks.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ArgumentsAreCheckedAsync()
    {
        var clients = Signal.Empty<IMqttClient>();
        var messages = Signal.Empty<MqttApplicationMessage>();

        await Assert.That(() => clients.PublishMany(messages, 0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => clients.PublishMany(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => clients.ToAsyncSource().PublishMany(messages.ToAsyncSource(), 0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => clients.ToAsyncSource().PublishMany(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Verifies that a command is not executed again after reconnects to a real broker.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task CommandIsNotRepeatedAfterReconnectsAsync()
    {
        const string ClientId = "publish-once";
        const int Reconnects = 2;
        await using var broker = await LiveMqttBroker.StartAsync();
        using var client = new MqttClientFactory().CreateMqttClient();
        var options = new MqttClientOptionsBuilder().WithClientId(ClientId).WithTcpServer("127.0.0.1", broker.Port).Build();
        var received = ResultChannel.CreateUnbounded<string>();
        broker.Server.InterceptingPublishAsync += args => received.Writer.WriteAsync(args.ApplicationMessage.Topic).AsTask();
        var connected = ResultChannel.CreateUnbounded<bool>();
        using var source = new TestSignal<IMqttClient>();
        var clients = source.WithClientOptions(options)
            .WithAutoReconnect(MqttReconnectPolicy.Fixed(TimeSpan.FromMilliseconds(1), 0)).Publish().RefCount();
        using var topics = new TestSignal<(string Topic, string Payload)>();
        var results = ResultChannel.CreateUnbounded<MqttClientPublishResult>();
        using var connections = clients.Subscribe(value => connected.Writer.TryWrite(value.IsConnected));
        using var publishing = clients.PublishMessage(topics, MqttQualityOfServiceLevel.AtLeastOnce, false)
            .Subscribe(result => results.Writer.TryWrite(result));
        source.OnNext(client);
        topics.OnNext((FirstTopic, Payload));
        await Assert.That(await ReadAsync(received)).IsEqualTo(FirstTopic);
        _ = await ReadAsync(results);
        _ = await ReadAsync(connected);

        for (var reconnect = 0; reconnect < Reconnects; reconnect++)
        {
            await broker.Server.DisconnectClientAsync(ClientId, new() { ReasonCode = MqttDisconnectReasonCode.AdministrativeAction });
            _ = await ReadAsync(connected);
        }

        topics.OnNext((SecondTopic, Payload));

        await Assert.That(await ReadAsync(received)).IsEqualTo(SecondTopic);
    }

    /// <summary>Publishes through one of the raw operations.</summary>
    /// <param name="kind">The operation.</param>
    /// <param name="clients">The clients.</param>
    /// <param name="topics">The topics to publish to.</param>
    /// <returns>The publish results.</returns>
    private static IObservable<MqttClientPublishResult> PublishRaw(
        string kind,
        IObservable<IMqttClient> clients,
        IObservable<string> topics)
    {
        var text = topics.Select(static topic => (Topic: topic, Payload));
        var bytes = topics.Select(static topic => (Topic: topic, Payload: BinaryPayload));
        var messages = topics.Select(CreateMessage);
        return kind switch
        {
            "many" => clients.PublishMany(messages),
            "many-async" => clients.ToAsyncSource().PublishMany(messages.ToAsyncSource()).ToObservable(),
            "complete" => clients.PublishMessage(messages),
            "complete-async" => clients.ToAsyncSource().PublishMessage(messages.ToAsyncSource()).ToObservable(),
            "text" => clients.PublishMessage(text),
            "text-async" => clients.ToAsyncSource().PublishMessage(text.ToAsyncSource()).ToObservable(),
            "text-builder-async" => clients.ToAsyncSource().PublishMessage(text.ToAsyncSource(), static _ => { }).ToObservable(),
            "bytes" => clients.PublishMessage(bytes),
            "bytes-async" => clients.ToAsyncSource().PublishMessage(bytes.ToAsyncSource()).ToObservable(),
            _ => clients.ToAsyncSource().PublishMessage(bytes.ToAsyncSource(), static _ => { }).ToObservable(),
        };
    }

    /// <summary>Publishes through one of the resilient operations.</summary>
    /// <param name="kind">The operation.</param>
    /// <param name="clients">The clients.</param>
    /// <param name="topics">The topics to publish to.</param>
    /// <returns>The processed messages.</returns>
    private static IObservable<ApplicationMessageProcessedEventArgs> PublishResilient(
        string kind,
        IObservable<IResilientMqttClient> clients,
        IObservable<string> topics)
    {
        var text = topics.Select(static topic => (Topic: topic, Payload));
        var bytes = topics.Select(static topic => (Topic: topic, Payload: BinaryPayload));
        var messages = topics.Select(CreateMessage);
        return kind switch
        {
            "complete" => clients.PublishMessage(messages),
            "complete-async" => clients.ToAsyncSource().PublishMessage(messages.ToAsyncSource()).ToObservable(),
            "text" => clients.PublishMessage(text),
            "text-async" => clients.ToAsyncSource().PublishMessage(text.ToAsyncSource()).ToObservable(),
            "bytes" => clients.PublishMessage(bytes),
            _ => clients.ToAsyncSource().PublishMessage(bytes.ToAsyncSource()).ToObservable(),
        };
    }

    /// <summary>Starts a publish that the test completes.</summary>
    /// <param name="started">Receives the completion of the publish.</param>
    /// <returns>The pending publish.</returns>
    private static Task<MqttClientPublishResult> StartPublish(Channel<TaskCompletionSource<MqttClientPublishResult>> started)
    {
        var completion = new TaskCompletionSource<MqttClientPublishResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = started.Writer.TryWrite(completion);
        return completion.Task;
    }

    /// <summary>Creates one message for each topic.</summary>
    /// <returns>The messages.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage[] CreateMessages() => Array.ConvertAll(Topics, CreateMessage);

    /// <summary>Creates a message.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage CreateMessage(string topic) =>
        new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(Payload).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build();

    /// <summary>Creates a successful result.</summary>
    /// <returns>The result.</returns>
    private static MqttClientPublishResult CreateResult() => new(1, MqttClientPublishReasonCode.Success, string.Empty, []);

    /// <summary>Reads the next value of a channel.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="channel">The channel.</param>
    /// <returns>The value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<T> ReadAsync<T>(Channel<T> channel) =>
        channel.Reader.ReadAsync().AsTask().WaitAsync(OperationTimeout);

    /// <summary>Throws for each result and records the failure of the sequence.</summary>
    /// <param name="onError">Receives the failure.</param>
    private sealed class ThrowingObserver(Action<Exception> onError) : IObserver<MqttClientPublishResult>
    {
        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnCompleted() => onError(new InvalidOperationException("The sequence must not complete."));

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnError(Exception error) => onError(error);

        /// <inheritdoc/>
        public void OnNext(MqttClientPublishResult value) => throw new InvalidOperationException("The observer failed.");
    }
}
