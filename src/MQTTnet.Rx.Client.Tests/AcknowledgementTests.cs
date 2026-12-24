// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ClientImplementation = MQTTnet.Rx.Client.Reactive.ResilientClient.Internal.ResilientMqttClient;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using ClientImplementation = MQTTnet.Rx.Client.ResilientClient.Internal.ResilientMqttClient;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies manual and processing-aware acknowledgement.</summary>
public sealed class AcknowledgementTests
{
    /// <summary>The topic of the sample messages.</summary>
    private const string Topic = "work/item";

    /// <summary>The reason of a refusal.</summary>
    private const string Reason = "unreadable";

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies messages are forwarded without automatic acknowledgement.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task WithManualAcknowledgeDisablesAutomaticAcknowledgementAsync(bool asynchronous)
    {
        var message = Receive([]);
        var source = Signal.Emit(message);
        var forwarded = await (asynchronous
            ? source.ToSignal().WithManualAcknowledge().ToObservable()
            : source.WithManualAcknowledge()).FirstAsync(Timeout);

        await Assert.That(forwarded).IsSameReferenceAs(message);
        await Assert.That(forwarded.AutoAcknowledge).IsFalse();
    }

    /// <summary>Verifies the operator can be applied more than once.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task WithManualAcknowledgeCanBeRepeatedAsync()
    {
        var message = Receive([]);
        var forwarded = await Signal.Emit(message).ToSignal()
            .WithManualAcknowledge().WithManualAcknowledge().FirstAsync(Timeout);

        await Assert.That(forwarded.AutoAcknowledge).IsFalse();
    }

    /// <summary>Verifies the broker receives the acknowledgement only after the work is done.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AcknowledgeAfterWaitsForWorkAsync(bool asynchronous)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var client = broker.BridgeClient;
        var steps = new List<string>();
        var acknowledged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var trace = client.TracePackets().WherePacketType(MqttControlPacketType.PubAck).Subscribe(packet =>
        {
            steps.Add($"{((MqttPubAckPacket)packet.Packet!).ReasonCode}");
            acknowledged.SetResult();
        });
        _ = await broker.ConnectClientsAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task ProcessAsync(MqttApplicationMessageReceivedEventArgs args, CancellationToken cancellationToken)
        {
            started.SetResult();
            await release.Task.WaitAsync(cancellationToken);
            steps.Add(args.ApplicationMessage.Topic);
        }

        var outcome = (asynchronous
            ? client.ObserveApplicationMessageReceived().AcknowledgeAfter(ProcessAsync).ToObservable()
            : client.ApplicationMessageReceived().AcknowledgeAfter(ProcessAsync)).FirstAsync(Timeout);
        _ = await client.SubscribeAsync(Topic, MqttQualityOfServiceLevel.AtLeastOnce);
        _ = await broker.ProbeClient.PublishStringAsync(Topic, "1", MqttQualityOfServiceLevel.AtLeastOnce);
        await started.Task.WaitAsync(Timeout);
        await client.PingAsync();
        await Assert.That(steps).IsEmpty();
        release.SetResult();

        var result = await outcome;
        await acknowledged.Task.WaitAsync(Timeout);
        await Assert.That(result.IsAcknowledged).IsTrue();
        await Assert.That(result.Error).IsNull();
        await Assert.That(string.Join(',', steps)).IsEqualTo($"{Topic},Success");
    }

    /// <summary>Verifies that a topic subscription delivers messages before MQTTnet acknowledges them.</summary>
    /// <param name="isResilient">Whether a resilient client receives the messages.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TopicSubscriptionWaitsForWorkAsync(bool isResilient)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var client = broker.BridgeClient;
        var steps = new ConcurrentQueue<string>();
        var acknowledged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var trace = client.TracePackets().WherePacketType(MqttControlPacketType.PubAck).Subscribe(packet =>
        {
            steps.Enqueue($"{((MqttPubAckPacket)packet.Packet!).ReasonCode}");
            acknowledged.SetResult();
        });
        using var resilient = new ClientImplementation(client, new MqttNetEventLogger());
        var options = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", broker.Port);
        _ = await broker.ProbeClient.ConnectAsync(options.WithClientId(broker.ProbeClientId).Build());
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task ProcessAsync(MqttApplicationMessageReceivedEventArgs args, CancellationToken cancellationToken)
        {
            started.SetResult();
            await release.Task.WaitAsync(cancellationToken);
            steps.Enqueue(args.ApplicationMessage.Topic);
        }

        var recorder = new TopicStreamRecorder<MqttAcknowledgeResult>();
        var messages = isResilient
            ? Signal.Emit<IResilientMqttClient>(resilient)
                .WithResilientClientOptions(builder => builder.WithClientOptions(options.WithClientId(broker.BridgeClientId)))
                .SubscribeToTopic(Topic, MqttQualityOfServiceLevel.AtLeastOnce)
            : Signal.Emit(client)
                .WithClientOptions(options.WithClientId(broker.BridgeClientId).Build())
                .SubscribeToTopic(Topic, MqttQualityOfServiceLevel.AtLeastOnce);
        using var subscription = await broker.SubscribeWhenReadyAsync(Topic, () => messages.AcknowledgeAfter(ProcessAsync).Subscribe(recorder));
        _ = await broker.ProbeClient.PublishStringAsync(Topic, "1", MqttQualityOfServiceLevel.AtLeastOnce);
        await started.Task.WaitAsync(Timeout);
        await client.PingAsync();
        await Assert.That(steps).IsEmpty();
        release.SetResult();

        await Assert.That((await recorder.WaitForCountAsync(1))[0].IsAcknowledged).IsTrue();
        await acknowledged.Task.WaitAsync(Timeout);
        await Assert.That(string.Join(',', steps)).IsEqualTo($"{Topic},Success");
    }

    /// <summary>Verifies messages are processed one after another in their order.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AcknowledgeAfterKeepsOrderAsync(bool asynchronous)
    {
        List<string> steps = [];
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = Receive(steps, "1");
        async Task ProcessAsync(MqttApplicationMessageReceivedEventArgs args, CancellationToken cancellationToken)
        {
            if (args == first)
            {
                await release.Task.WaitAsync(cancellationToken);
            }

            steps.Add($"process {args.ClientId}");
        }

        var source = Signal.FromEnumerable([first, Receive(steps, "2")]);
        var results = (asynchronous
            ? source.ToSignal().AcknowledgeAfter(ProcessAsync).ToObservable()
            : source.AcknowledgeAfter(ProcessAsync)).CollectAsync(Timeout);
        await Assert.That(steps).IsEmpty();
        release.SetResult();
        _ = await results;

        await Assert.That(string.Join(',', steps)).IsEqualTo("process 1,Success 1,process 2,Success 2");
    }

    /// <summary>Verifies a failed message stays unacknowledged and the next one is processed.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AcknowledgeAfterLeavesFailedMessageAsync(bool asynchronous)
    {
        List<string> acknowledgements = [];
        var failure = new InvalidOperationException("disk full");
        var failed = Receive(acknowledgements, "1");
        var source = Signal.FromEnumerable([failed, Receive(acknowledgements, "2")]);
        Task ProcessAsync(MqttApplicationMessageReceivedEventArgs args, CancellationToken cancellationToken) =>
            args == failed ? throw failure : Task.CompletedTask.WaitAsync(cancellationToken);
        var results = await (asynchronous
            ? source.ToSignal().AcknowledgeAfter(ProcessAsync).ToObservable()
            : source.AcknowledgeAfter(ProcessAsync)).CollectAsync(Timeout);

        await Assert.That(results[0]).IsEqualTo(new(failed, false, failure));
        await Assert.That(failed.ProcessingFailed).IsTrue();
        await Assert.That(results[1].IsAcknowledged).IsTrue();
        await Assert.That(string.Join(',', acknowledgements)).IsEqualTo("Success 2");
    }

    /// <summary>Verifies a failed message is refused when the caller supplies a reason code.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AcknowledgeAfterRefusesFailedMessageAsync(bool asynchronous)
    {
        List<string> acknowledgements = [];
        var failure = new FormatException(Reason);
        var source = Signal.Emit(Receive(acknowledgements, "1"));
        Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process = (_, _) => Task.FromException(failure);
        const MqttApplicationMessageReceivedReasonCode reasonCode = MqttApplicationMessageReceivedReasonCode.PayloadFormatInvalid;
        var results = await (asynchronous
            ? source.ToSignal().AcknowledgeAfter(process, reasonCode).ToObservable()
            : source.AcknowledgeAfter(process, reasonCode)).CollectAsync(Timeout);

        await Assert.That(results[0].IsAcknowledged).IsTrue();
        await Assert.That(results[0].Error).IsSameReferenceAs(failure);
        await Assert.That(string.Join(',', acknowledgements)).IsEqualTo("PayloadFormatInvalid 1");
    }

    /// <summary>Verifies a failed acknowledgement is reported.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task AcknowledgeAfterReportsFailedAcknowledgementAsync()
    {
        var disconnected = new InvalidOperationException("offline");
        var failure = new FormatException(Reason);
        MqttApplicationMessageReceivedEventArgs CreateMessage() => new("1", new() { Topic = Topic }, new(), (_, _) => Task.FromException(disconnected));

        var processed = await Signal.Emit(CreateMessage())
            .AcknowledgeAfter(static (_, _) => Task.CompletedTask).FirstAsync(Timeout);
        var failed = await Signal.Emit(CreateMessage())
            .AcknowledgeAfter((_, _) => throw failure, MqttApplicationMessageReceivedReasonCode.UnspecifiedError).FirstAsync(Timeout);

        await Assert.That(processed.IsAcknowledged).IsFalse();
        await Assert.That(processed.Error).IsSameReferenceAs(disconnected);
        await Assert.That(failed.IsAcknowledged).IsFalse();
        await Assert.That(failed.Error).IsSameReferenceAs(failure);
    }

    /// <summary>Verifies disposal cancels the work and leaves its message unacknowledged.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task DisposalLeavesMessageUnacknowledgedAsync(bool asynchronous)
    {
        List<string> acknowledgements = [];
        var message = Receive(acknowledgements, "1");
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task WaitAsync(CancellationToken cancellationToken)
        {
            started.SetResult();
            try
            {
                await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
            }
            finally
            {
                cancelled.SetResult();
            }
        }

        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        const MqttApplicationMessageReceivedReasonCode reasonCode = MqttApplicationMessageReceivedReasonCode.UnspecifiedError;
        if (asynchronous)
        {
            var observer = new RecordingObserverAsync<MqttAcknowledgeResult>();
            await using (await source.ToSignal().AcknowledgeAfter((_, token) => WaitAsync(token), reasonCode).SubscribeAsync(observer, CancellationToken.None))
            {
                source.OnNext(message);
                await started.Task.WaitAsync(Timeout);
            }
        }
        else
        {
            using var subscription = source.AcknowledgeAfter((_, token) => WaitAsync(token), reasonCode).Subscribe();
            source.OnNext(message);
            await started.Task.WaitAsync(Timeout);
        }

        await cancelled.Task.WaitAsync(Timeout);
        await Assert.That(acknowledgements).IsEmpty();
        await Assert.That(message.AutoAcknowledge).IsFalse();
    }

    /// <summary>Verifies one message can be acknowledged by hand.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task AcknowledgeSendsAcknowledgementAsync()
    {
        List<string> acknowledgements = [];
        _ = await Receive(acknowledgements, "1").Acknowledge().FirstAsync(Timeout);
        _ = await Receive(acknowledgements, "2").ObserveAcknowledge().FirstAsync(Timeout);

        await Assert.That(string.Join(',', acknowledgements)).IsEqualTo("Success 1,Success 2");
    }

    /// <summary>Verifies one message can be refused by hand.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectSendsReasonAsync()
    {
        List<string> acknowledgements = [];
        var first = Receive(acknowledgements, "1");
        var second = Receive(acknowledgements, "2");
        _ = await first.Reject(MqttApplicationMessageReceivedReasonCode.NotAuthorized, Reason).FirstAsync(Timeout);
        _ = await second.ObserveReject(MqttApplicationMessageReceivedReasonCode.QuotaExceeded, null).FirstAsync(Timeout);

        await Assert.That(string.Join(',', acknowledgements)).IsEqualTo("NotAuthorized 1,QuotaExceeded 2");
        await Assert.That(first.ResponseReasonString).IsEqualTo(Reason);
        await Assert.That(second.ResponseReasonString).IsNull();
    }

    /// <summary>Verifies missing arguments are rejected.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectsMissingArgumentsAsync()
    {
        MqttApplicationMessageReceivedEventArgs missing = null!;
        var source = Signal.Emit(Receive([]));

        await Assert.That(() => source.AcknowledgeAfter(null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => ((IObservableAsync<MqttApplicationMessageReceivedEventArgs>)null!).AcknowledgeAfter(static (_, _) => Task.CompletedTask))
            .Throws<ArgumentNullException>();
        await Assert.That(() => missing.Acknowledge()).Throws<ArgumentNullException>();
        await Assert.That(() => missing.ObserveAcknowledge()).Throws<ArgumentNullException>();
        await Assert.That(() => missing.Reject(default, null)).Throws<ArgumentNullException>();
        await Assert.That(() => missing.ObserveReject(default, null)).Throws<ArgumentNullException>();
    }

    /// <summary>Creates a received message that records its acknowledgement.</summary>
    /// <param name="acknowledgements">Receives the reason code and the identifier of acknowledged messages.</param>
    /// <param name="id">The identifier of the message.</param>
    /// <returns>The received message.</returns>
    private static MqttApplicationMessageReceivedEventArgs Receive(List<string> acknowledgements, string id = "0") =>
        new(id, new() { Topic = Topic }, new(), (args, _) =>
        {
            acknowledgements.Add($"{args.ReasonCode} {id}");
            return Task.CompletedTask;
        });
}
