// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Extensions.TopicTemplate;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Extensions.TopicTemplate.Reactive;
#else
using MQTTnet.Rx.Extensions.TopicTemplate;
#endif
using MQTTnet.Server;
using NSubstitute;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;
using ReactiveUI.Primitives.Signals;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies topic-template streams and subscription operations against a live broker.</summary>
public sealed class TopicTemplateMessageTests
{
    /// <summary>The name of the template parameter.</summary>
    private const string Parameter = "machine";

    /// <summary>The value of the template parameter.</summary>
    private const string Machine = "press-1";

    /// <summary>A topic that matches the template.</summary>
    private const string Topic = "factory/press-1/state";

    /// <summary>A topic below a topic that matches the template.</summary>
    private const string SubtreeTopic = "factory/press-1/state/detail";

    /// <summary>The filter of the template.</summary>
    private const string Filter = "factory/+/state";

    /// <summary>The filter of the template and its subtree.</summary>
    private const string SubtreeFilter = "factory/+/state/#";

    /// <summary>The template under test.</summary>
    private static readonly MqttTopicTemplate Template = new("factory/{machine}/state");

    /// <summary>The second template of a batch subscription.</summary>
    private static readonly MqttTopicTemplate OtherTemplate = new("factory/{machine}/alarm");

    /// <summary>Verifies that a subscription is returned before the broker answers and that disposing it cancels the operation.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveOperations_ReturnSubscriptionBeforeResponseAsync()
    {
        using var client = Substitute.For<IMqttClient>();
        var tokens = new List<CancellationToken>();
        _ = client.SubscribeAsync(Arg.Any<MqttClientSubscribeOptions>(), Arg.Any<CancellationToken>())
            .Returns(call => WaitForCancellationAsync<MqttClientSubscribeResult>(tokens, call.Arg<CancellationToken>()));
        _ = client.PublishAsync(Arg.Any<MqttApplicationMessage>(), Arg.Any<CancellationToken>())
            .Returns(call => WaitForCancellationAsync<MqttClientPublishResult>(tokens, call.Arg<CancellationToken>()));

        var subscribing = await client.ObserveSubscribeTopicTemplate(Template)
            .SubscribeAsync(static (_, _) => ValueTask.CompletedTask, CancellationToken.None)
            .AsTask()
            .WaitAsync(ServerTestSupport.Timeout);
        var publishing = await client.ObservePublishTopicTemplate(Template.WithParameter(Parameter, Machine))
            .SubscribeAsync(static (_, _) => ValueTask.CompletedTask, CancellationToken.None)
            .AsTask()
            .WaitAsync(ServerTestSupport.Timeout);
        await subscribing.DisposeAsync().AsTask().WaitAsync(ServerTestSupport.Timeout);
        await publishing.DisposeAsync().AsTask().WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(tokens.ConvertAll(static token => token.IsCancellationRequested)).IsEquivalentTo([true, true]);
    }

    /// <summary>Verifies that messages keep their parameters and that disposing removes the broker subscription.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task TopicTemplateMessages_EmitParametersAndUnsubscribeAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var unsubscribed = CaptureUnsubscribe(broker.Server);
        var recorder = new SignalRecorder<MqttTopicTemplateMessage>();
        var subscription = await broker.SubscribeWhenReadyAsync(
            Filter,
            () => broker.BridgeClient.TopicTemplateMessages(Template).Subscribe(recorder));

        _ = await broker.BridgeClient.SubscribeAsync("factory/ignored");
        _ = await broker.ProbeClient.PublishStringAsync("factory/ignored", "0");
        _ = await broker.ProbeClient.PublishStringAsync(Topic, "1");
        var received = await recorder.NextAsync();
        subscription.Dispose();

        await Assert.That(received.Message.Topic).IsEqualTo(Topic);
        await Assert.That(received.Parameters[Parameter]).IsEqualTo(Machine);
        await Assert.That(await unsubscribed.WaitAsync(ServerTestSupport.Timeout)).IsEqualTo(Filter);
    }

    /// <summary>Verifies that an asynchronous stream can include the subtree of a template.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveTopicTemplateMessages_IncludeSubtreeAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var unsubscribed = CaptureUnsubscribe(broker.Server);
        var recorder = new SignalRecorder<MqttTopicTemplateMessage>();
        var subscription = await broker.BridgeClient
            .ObserveTopicTemplateMessages(Template, MqttQualityOfServiceLevel.AtLeastOnce, true)
            .SubscribeAsync(recorder, CancellationToken.None);

        _ = await broker.ProbeClient.PublishStringAsync(SubtreeTopic, "1");
        var received = await recorder.NextAsync();
        await subscription.DisposeAsync();

        await Assert.That(received.Message.Topic).IsEqualTo(SubtreeTopic);
        await Assert.That(received.Parameters[Parameter]).IsEqualTo(Machine);
        await Assert.That(await unsubscribed.WaitAsync(ServerTestSupport.Timeout)).IsEqualTo(SubtreeFilter);
    }

    /// <summary>Verifies that a refused subscription ends the streams with a failure.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task TopicTemplateMessages_FailWhenBrokerRefusesSubscriptionAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        broker.Server.InterceptingSubscriptionAsync += static eventArgs =>
        {
            eventArgs.Response.ReasonCode = MqttSubscribeReasonCode.NotAuthorized;
            eventArgs.ProcessSubscription = false;
            return Task.CompletedTask;
        };
        var recorder = new SignalRecorder<MqttTopicTemplateMessage>();

        using var subscription = broker.BridgeClient
            .TopicTemplateMessages(Template, MqttQualityOfServiceLevel.AtLeastOnce)
            .Subscribe(recorder);

        await Assert.That(await recorder.EndAsync()).IsTypeOf<MqttCommunicationException>();
        await Assert.That(async () => await broker.BridgeClient.ObserveTopicTemplateMessages(Template)
                .SubscribeAsync(new SignalRecorder<MqttTopicTemplateMessage>(), CancellationToken.None))
            .Throws<MqttCommunicationException>();
    }

    /// <summary>Verifies that a stream of a closed connection can be disposed more than once.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveTopicTemplateMessages_DisposeAfterConnectionEndedAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var subscription = await broker.BridgeClient
            .ObserveTopicTemplateMessages(Template, MqttQualityOfServiceLevel.AtMostOnce)
            .SubscribeAsync(new SignalRecorder<MqttTopicTemplateMessage>(), CancellationToken.None);
        await broker.BridgeClient.DisconnectAsync(new(), CancellationToken.None);

        await subscription.DisposeAsync().AsTask().WaitAsync(ServerTestSupport.Timeout);
        await subscription.DisposeAsync().AsTask().WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(broker.BridgeClient.IsConnected).IsFalse();
    }

    /// <summary>Verifies that received-message streams can be read with and without the subtree.</summary>
    /// <param name="template">The template text.</param>
    /// <param name="subtree">Whether to include the subtree.</param>
    /// <param name="expected">The matching topics.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments("factory/{machine}/state", false, new[] { Topic })]
    [Arguments("factory/{machine}/state", true, new[] { Topic, SubtreeTopic })]
    [Arguments("factory/{machine}/", true, new[] { Topic, SubtreeTopic })]
    [Arguments("factory/{machine}/#", true, new[] { Topic, SubtreeTopic })]
    public async Task SelectTopicTemplateMessages_KeepMessageAndParametersAsync(string template, bool subtree, string[] expected)
    {
        var topicTemplate = new MqttTopicTemplate(template);
        var messages = new[] { CreateReceived("other/topic"), CreateReceived(Topic), CreateReceived(SubtreeTopic) };
        var source = Signal.FromEnumerable(messages);
        var asynchronousSource = SignalAsync.FromEnumerable(messages);

        var selected = await source.SelectTopicTemplateMessages(topicTemplate, subtree).CollectAsync(ServerTestSupport.Timeout);
        var parameters = await source.SelectTopicTemplateParameters(topicTemplate, subtree).CollectAsync(ServerTestSupport.Timeout);
        var recorder = new SignalRecorder<MqttTopicTemplateMessage>();
        await using var messageSubscription = await asynchronousSource.SelectTopicTemplateMessages(topicTemplate, subtree)
            .SubscribeAsync(recorder, CancellationToken.None);
        var parameterRecorder = new SignalRecorder<IReadOnlyDictionary<string, string>>();
        await using var parameterSubscription = await asynchronousSource.SelectTopicTemplateParameters(topicTemplate, subtree)
            .SubscribeAsync(parameterRecorder, CancellationToken.None);

        await Assert.That(selected.ConvertAll(static value => value.Message.Topic)).IsEquivalentTo(expected);
        await Assert.That(parameters.ConvertAll(static value => value[Parameter])).Contains(Machine);
        foreach (var topic in expected)
        {
            await Assert.That((await recorder.NextAsync()).Message.Topic).IsEqualTo(topic);
            await Assert.That((await parameterRecorder.NextAsync())[Parameter]).IsEqualTo(Machine);
        }
    }

    /// <summary>Verifies that the default selection excludes the subtree.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SelectTopicTemplateMessages_ExcludeSubtreeByDefaultAsync()
    {
        var messages = new[] { CreateReceived(SubtreeTopic), CreateReceived(Topic) };

        var synchronous = await Signal.FromEnumerable(messages).SelectTopicTemplateMessages(Template)
            .FirstAsync(ServerTestSupport.Timeout);
        var asynchronous = await SignalAsync.FromEnumerable(messages).SelectTopicTemplateMessages(Template)
            .FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(synchronous.Message.Topic).IsEqualTo(Topic);
        await Assert.That(asynchronous.Message.Topic).IsEqualTo(Topic);
    }

    /// <summary>Verifies that several templates can be subscribed at once and removed again.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SubscriptionOperations_AddAndRemoveTemplatesAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var client = broker.BridgeClient;
        MqttTopicTemplate[] templates = [Template, OtherTemplate];

        var defaults = await client.SubscribeTopicTemplates(templates).FirstAsync(ServerTestSupport.Timeout);
        var observedDefaults = await client.ObserveSubscribeTopicTemplates(templates).FirstAsync(ServerTestSupport.Timeout);
        var configured = await client.SubscribeTopicTemplates(templates, static filter => filter.WithExactlyOnceQoS())
            .FirstAsync(ServerTestSupport.Timeout);
        var observedConfigured = await client
            .ObserveSubscribeTopicTemplates(templates, static filter => filter.WithAtLeastOnceQoS())
            .FirstAsync(ServerTestSupport.Timeout);
        var removed = await client.UnsubscribeTopicTemplate(Template).FirstAsync(ServerTestSupport.Timeout);
        var removedTree = await client.UnsubscribeTopicTemplate(Template, true).FirstAsync(ServerTestSupport.Timeout);
        var observedRemoved = await client.ObserveUnsubscribeTopicTemplate(OtherTemplate).FirstAsync(ServerTestSupport.Timeout);
        var observedRemovedTree = await client.ObserveUnsubscribeTopicTemplate(OtherTemplate, true)
            .FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(ReadCodes(defaults)).IsEquivalentTo(
            [MqttClientSubscribeResultCode.GrantedQoS0, MqttClientSubscribeResultCode.GrantedQoS0]);
        await Assert.That(ReadCodes(observedDefaults)).IsEquivalentTo(ReadCodes(defaults));
        await Assert.That(ReadCodes(configured)).IsEquivalentTo(
            [MqttClientSubscribeResultCode.GrantedQoS2, MqttClientSubscribeResultCode.GrantedQoS2]);
        await Assert.That(ReadCodes(observedConfigured)).IsEquivalentTo(
            [MqttClientSubscribeResultCode.GrantedQoS1, MqttClientSubscribeResultCode.GrantedQoS1]);
        await Assert.That(ReadCode(removed)).IsEqualTo(MqttClientUnsubscribeResultCode.Success);
        await Assert.That(ReadCode(removedTree)).IsEqualTo(MqttClientUnsubscribeResultCode.NoSubscriptionExisted);
        await Assert.That(ReadCode(observedRemoved)).IsEqualTo(MqttClientUnsubscribeResultCode.Success);
        await Assert.That(ReadCode(observedRemovedTree)).IsEqualTo(MqttClientUnsubscribeResultCode.NoSubscriptionExisted);
        await Assert.That(() => client.SubscribeTopicTemplates([])).Throws<ArgumentException>();
    }

    /// <summary>Verifies that client sequences can subscribe, publish and receive.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ClientSequences_SubscribePublishAndReceiveAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        const MqttQualityOfServiceLevel Quality = MqttQualityOfServiceLevel.AtLeastOnce;
        var bridge = SignalAsync.Return(broker.BridgeClient);
        var concrete = Template.WithParameter(Parameter, Machine);

        var subscribed = await broker.Bridge.SubscribeTopicTemplate(Template, Quality).FirstAsync(ServerTestSupport.Timeout);
        var observedSubscribed = await bridge.SubscribeTopicTemplate(Template, Quality).FirstAsync(ServerTestSupport.Timeout);
        var synchronous = new SignalRecorder<MqttTopicTemplateMessage>();
        using var synchronousSubscription = await broker.SubscribeWhenReadyAsync(
            Filter,
            () => broker.Bridge.TopicTemplateMessages(Template, Quality).Subscribe(synchronous));
        var asynchronous = new SignalRecorder<MqttTopicTemplateMessage>();
        await using var asynchronousSubscription = await bridge.TopicTemplateMessages(Template, Quality)
            .SubscribeAsync(asynchronous, CancellationToken.None);
        var published = await broker.Probe.PublishTopicTemplate(concrete, static message => message.WithPayload("1"))
            .FirstAsync(ServerTestSupport.Timeout);
        var observedPublished = await SignalAsync.Return(broker.ProbeClient)
            .PublishTopicTemplate(concrete, static message => message.WithPayload("2"))
            .FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(ReadCodes(subscribed)).IsEquivalentTo([MqttClientSubscribeResultCode.GrantedQoS1]);
        await Assert.That(ReadCodes(observedSubscribed)).IsEquivalentTo([MqttClientSubscribeResultCode.GrantedQoS1]);
        await Assert.That(published.IsSuccess).IsTrue();
        await Assert.That(observedPublished.IsSuccess).IsTrue();
        await Assert.That((await synchronous.NextAsync()).Parameters[Parameter]).IsEqualTo(Machine);
        await Assert.That((await asynchronous.NextAsync()).Parameters[Parameter]).IsEqualTo(Machine);
    }

    /// <summary>Captures the next removed topic filter of a broker.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>A task that produces the topic filter.</returns>
    private static Task<string> CaptureUnsubscribe(MqttServer server)
    {
        var unsubscribed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.ClientUnsubscribedTopicAsync += eventArgs =>
        {
            _ = unsubscribed.TrySetResult(eventArgs.TopicFilter);
            return Task.CompletedTask;
        };
        return unsubscribed.Task;
    }

    /// <summary>Records the token of an operation that ends only when it is cancelled.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="tokens">Receives the token.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that never produces a result.</returns>
    private static Task<T> WaitForCancellationAsync<T>(List<CancellationToken> tokens, CancellationToken cancellationToken)
    {
        tokens.Add(cancellationToken);
        return new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously).Task.WaitAsync(cancellationToken);
    }

    /// <summary>Creates a received message.</summary>
    /// <param name="topic">The message topic.</param>
    /// <returns>The received message.</returns>
    private static MqttApplicationMessageReceivedEventArgs CreateReceived(string topic) =>
        new("client", new() { Topic = topic }, new(), null!);

    /// <summary>Reads the result codes of a subscribe operation.</summary>
    /// <param name="result">The subscribe result.</param>
    /// <returns>The result codes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientSubscribeResultCode[] ReadCodes(MqttClientSubscribeResult result) =>
        Array.ConvertAll<MqttClientSubscribeResultItem, MqttClientSubscribeResultCode>([.. result.Items], static item => item.ResultCode);

    /// <summary>Reads the result code of an unsubscribe operation with one filter.</summary>
    /// <param name="result">The unsubscribe result.</param>
    /// <returns>The result code.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientUnsubscribeResultCode ReadCode(MqttClientUnsubscribeResult result) =>
        new List<MqttClientUnsubscribeResultItem>(result.Items)[0].ResultCode;
}
