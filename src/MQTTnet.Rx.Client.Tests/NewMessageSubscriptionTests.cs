// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies topic subscriptions that leave out the messages which arrived before.</summary>
public sealed class NewMessageSubscriptionTests
{
    /// <summary>The subscribed topic.</summary>
    private const string Topic = "new-messages/topic";

    /// <summary>A filter that also matches the topic.</summary>
    private const string OverlappingFilter = "new-messages/#";

    /// <summary>The payload that arrives before the subscription.</summary>
    private const string OldPayload = "old";

    /// <summary>The payload that arrives after the subscription.</summary>
    private const string NewPayload = "new";

    /// <summary>The payload that arrives while the client sequence is down.</summary>
    private const string MissedPayload = "missed";

    /// <summary>The text of a source error.</summary>
    private const string ErrorText = "source";

    /// <summary>The attempt after one restart, and the factor of the delays.</summary>
    private const int Two = 2;

    /// <summary>The delay before the first retry.</summary>
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);

    /// <summary>The longest time a test waits for a condition.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>The policy of the tests, which has no jitter.</summary>
    private static readonly MqttReconnectPolicy Policy = new(FirstDelay, TimeSpan.FromMinutes(1), Two, 0, 0);

    /// <summary>Verifies that only the usual subscription starts with the latest message of the topic.</summary>
    /// <param name="kind">The client sequence.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MatrixDataSource]
    public async Task OldMessageIsLeftOutAsync([Matrix] BridgeClientKind kind)
    {
        using var client = new TopicSender(kind);
        var usual = new TopicStreamRecorder<string>();
        var recorder = new TopicStreamRecorder<string>();
        using var first = client.Messages(Topic).Subscribe(static _ => { });
        await client.SendAsync(Topic, OldPayload);

        using var second = client.Messages(Topic).ToUtf8String().Subscribe(usual);
        using var subscription = SubscribeToNewMessages(client, kind).ToUtf8String().Subscribe(recorder);
        await client.SendAsync(Topic, NewPayload);

        await Assert.That(await recorder.WaitForCountAsync(1)).IsEquivalentTo([NewPayload]);
        await Assert.That(await usual.WaitForCountAsync(Two)).IsEquivalentTo([OldPayload, NewPayload]);
    }

    /// <summary>Verifies that a sequence starts with its first observer, and starts anew after its last observer left.</summary>
    /// <param name="kind">The client sequence.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MatrixDataSource]
    public async Task SequenceStartsWithItsFirstObserverAsync([Matrix] BridgeClientKind kind)
    {
        using var client = new TopicSender(kind);
        var recorder = new TopicStreamRecorder<string>();
        using var other = client.Messages(Topic).Subscribe(static _ => { });
        var messages = SubscribeToNewMessages(client, kind).ToUtf8String();
        await client.SendAsync(Topic, OldPayload);
        messages.Subscribe(static _ => { }).Dispose();
        await client.SendAsync(Topic, MissedPayload);

        using var subscription = messages.Subscribe(recorder);
        await client.SendAsync(Topic, NewPayload);

        await Assert.That(await recorder.WaitForCountAsync(1)).IsEquivalentTo([NewPayload]);
    }

    /// <summary>Verifies that a pipeline never receives the message whose observer started it.</summary>
    /// <param name="kind">The client sequence.</param>
    /// <param name="overlappingFirst">Whether the client serves the overlapping filter before the topic.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MatrixDataSource]
    public async Task MessageThatStartsThePipelineIsLeftOutAsync([Matrix] BridgeClientKind kind, [Matrix] bool overlappingFirst)
    {
        using var client = new TopicSender(kind);
        using var started = new SingleDisposable();
        var recorder = new TopicStreamRecorder<string>();
        using var first = Observe(overlappingFirst);
        using var second = Observe(!overlappingFirst);

        await client.SendAsync(Topic, OldPayload);
        await client.SendAsync(Topic, NewPayload);

        await Assert.That(await recorder.WaitForCountAsync(1)).IsEquivalentTo([NewPayload]);

        IDisposable Observe(bool overlapping) => overlapping
            ? client.Messages(OverlappingFilter).Subscribe(message =>
            {
                if (message.ApplicationMessage.ConvertPayloadToString() == OldPayload)
                {
                    started.Create(SubscribeToNewMessages(client, kind).ToUtf8String().Subscribe(recorder));
                }
            })
            : client.Messages(Topic).Subscribe(static _ => { });
    }

    /// <summary>Verifies that the latest message which arrives before the first client is still delivered.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LatestMessageBeforeTheFirstClientIsDeliveredAsync()
    {
        using var client = new ScriptedMqttClient();
        using var clients = new TestSignal<IMqttClient>();
        var recorder = new TopicStreamRecorder<string>();
        using var other = new OpenSource<IMqttClient>(client).SubscribeToTopic(Topic).Subscribe();
        await SendAsync(client, OldPayload);
        using var subscription = clients.SubscribeToNewMessages(Topic).ToUtf8String().Subscribe(recorder);

        await SendAsync(client, MissedPayload);
        await SendAsync(client, NewPayload);
        clients.OnNext(client);

        await Assert.That(await recorder.WaitForCountAsync(1)).IsEquivalentTo([NewPayload]);
    }

    /// <summary>Verifies that a client sequence which starts again delivers a missed message, and an old one never.</summary>
    /// <param name="missesMessage">Whether a message arrives while the client sequence is down.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RestartedSourceDeliversMissedMessageAsync(bool missesMessage)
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
        using var other = new OpenSource<IMqttClient>(client).SubscribeToTopic(Topic).Subscribe();
        await SendAsync(client, OldPayload);
        var request = TopicSubscriptionRequest.Create(Topic, MqttQualityOfServiceLevel.AtMostOnce);
        using var subscription = TopicSubscriptionStream.CreateForNewMessages(clients, request, true, new(Policy, time))
            .ToUtf8String().Subscribe(recorder);

        source!.OnError(new InvalidOperationException(ErrorText));
        if (missesMessage)
        {
            await SendAsync(client, MissedPayload);
        }

        await time.WaitForTimerAsync(FirstDelay);
        time.Advance(FirstDelay);
        await restarted.Task.WaitAsync(WaitLimit);
        await SendAsync(client, NewPayload);

        string[] expected = missesMessage ? [MissedPayload, NewPayload] : [NewPayload];
        await Assert.That(await recorder.WaitForCountAsync(expected.Length)).IsEquivalentTo(expected);
    }

    /// <summary>Verifies that a source failure reaches the observer without a retry.</summary>
    /// <param name="kind">The client sequence.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MatrixDataSource]
    public async Task SourceFailureIsForwardedAsync([Matrix] BridgeClientKind kind)
    {
        using var clients = new TestSignal<IMqttClient>();
        using var resilientClients = new TestSignal<IResilientMqttClient>();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = (kind switch
        {
            BridgeClientKind.Standard => clients.SubscribeToNewMessages(Topic, false),
            BridgeClientKind.Resilient => resilientClients.SubscribeToNewMessages(Topic, false),
            BridgeClientKind.AsynchronousStandard => clients.ToSignal().SubscribeToNewMessages(Topic, false).ToObservable(),
            _ => resilientClients.ToSignal().SubscribeToNewMessages(Topic, false).ToObservable(),
        }).Subscribe(recorder);

        clients.OnError(new InvalidOperationException(ErrorText));
        resilientClients.OnError(new InvalidOperationException(ErrorText));

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<InvalidOperationException>();
    }

    /// <summary>Verifies that missing arguments are refused.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task InvalidArgumentsAreRefusedAsync()
    {
        using var client = new TopicSender(false);
        IObservable<IMqttClient> missing = null!;
        IObservableAsync<IMqttClient> missingAsynchronous = null!;
        IObservableAsync<IResilientMqttClient> missingResilient = null!;

        await Assert.That(() => client.Raw.SubscribeToNewMessages(" ")).Throws<ArgumentException>();
        await Assert.That(() => client.Resilient.SubscribeToNewMessages(" ")).Throws<ArgumentException>();
        await Assert.That(() => missing.SubscribeToNewMessages(Topic)).Throws<ArgumentNullException>();
        await Assert.That(() => missingAsynchronous.SubscribeToNewMessages(Topic)).Throws<ArgumentNullException>();
        await Assert.That(() => missingResilient.SubscribeToNewMessages(Topic)).Throws<ArgumentNullException>();
    }

    /// <summary>Subscribes to the new messages of the topic.</summary>
    /// <param name="client">The client.</param>
    /// <param name="kind">The client sequence.</param>
    /// <returns>The messages.</returns>
    private static IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(TopicSender client, BridgeClientKind kind) => kind switch
    {
        BridgeClientKind.Standard => client.Raw.SubscribeToNewMessages(Topic),
        BridgeClientKind.Resilient => client.Resilient.SubscribeToNewMessages(Topic),
        BridgeClientKind.AsynchronousStandard => client.AsynchronousRaw.SubscribeToNewMessages(Topic).ToObservable(),
        _ => client.AsynchronousResilient.SubscribeToNewMessages(Topic).ToObservable(),
    };

    /// <summary>Delivers a message to the client.</summary>
    /// <param name="client">The client.</param>
    /// <param name="payload">The payload.</param>
    /// <returns>A task that completes when the client has handled the message.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static Task SendAsync(ScriptedMqttClient client, string payload) =>
        client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(Topic, payload));
}
