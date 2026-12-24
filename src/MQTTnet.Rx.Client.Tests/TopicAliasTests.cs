// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.Logger;
using MQTTnet.Exceptions;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;

#if REACTIVE_SHIM
using ClientImplementation = MQTTnet.Rx.Client.Reactive.ResilientClient.Internal.ResilientMqttClient;
#else
using ClientImplementation = MQTTnet.Rx.Client.ResilientClient.Internal.ResilientMqttClient;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies topic aliases of received and published messages.</summary>
public sealed class TopicAliasTests
{
    /// <summary>The first topic.</summary>
    private const string FirstTopic = "alias/one";

    /// <summary>The second topic.</summary>
    private const string SecondTopic = "alias/two";

    /// <summary>The third topic.</summary>
    private const string ThirdTopic = "alias/three";

    /// <summary>The filter that matches every topic of the tests.</summary>
    private const string Filter = "alias/#";

    /// <summary>The number of messages after one repetition.</summary>
    private const int Two = 2;

    /// <summary>The number of messages after two repetitions.</summary>
    private const int Three = 3;

    /// <summary>The longest time a test waits for the broker.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that topic pipelines receive messages which carry only an alias.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PipelineReceivesAliasedMessagesAsync()
    {
        using var client = new ScriptedMqttClient();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = new OpenSource<IMqttClient>(client).SubscribeToTopic(Filter).Subscribe(recorder);

        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(FirstTopic, 1));
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, 1));
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(SecondTopic, 1));
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, 1));

        await Assert.That(GetTopics(recorder)).IsEqualTo($"{FirstTopic} {FirstTopic} {SecondTopic} {SecondTopic}");
    }

    /// <summary>Verifies that an alias which the broker defined before a pipeline started still has its topic.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PipelineKnowsAliasesOfEarlierMessagesAsync()
    {
        using var client = new ScriptedMqttClient();
        client.ConnectHandler = async (options, _) =>
        {
            await client.RaiseConnectingAsync(options);
            client.SetConnected(true);
            return new();
        };
        var options = new MqttClientOptionsBuilder().WithTcpServer("localhost").WithTopicAliasMaximum(1).Build();
        for (var connection = 0; connection < Two; connection++)
        {
            client.SetConnected(false);
            _ = await client.Connect(options).FirstAsync(WaitLimit);
        }

        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(FirstTopic, 1));
        var handlers = client.GetMessageHandlerCount();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = new OpenSource<IMqttClient>(client).SubscribeToTopic(Filter).Subscribe(recorder);

        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, 1));

        await Assert.That(GetTopics(recorder)).IsEqualTo(FirstTopic);
        await Assert.That(handlers).IsEqualTo(1);
    }

    /// <summary>Verifies that aliases do not outlive their connection.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task NewConnectionForgetsAliasesAsync()
    {
        using var client = new ScriptedMqttClient();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = new OpenSource<IMqttClient>(client).SubscribeToTopic(Filter).Subscribe(recorder);
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(FirstTopic, 1));

        await client.RaiseConnectingAsync();
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, 1));

        await Assert.That(GetTopics(recorder)).IsEqualTo(FirstTopic);
    }

    /// <summary>Verifies that the resilient client resolves aliases before it raises its events.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ResilientClientResolvesAliasesAsync()
    {
        using var client = new ScriptedMqttClient();
        using var resilient = new ClientImplementation(client, new MqttNetEventLogger());
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = resilient.ApplicationMessageReceived.Subscribe(recorder);

        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(FirstTopic, 1));
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, 1));

        await Assert.That(GetTopics(recorder)).IsEqualTo($"{FirstTopic} {FirstTopic}");
    }

    /// <summary>Verifies that the operators resolve aliases of other message sequences.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task OperatorsResolveAliasesAsync()
    {
        using var client = new ScriptedMqttClient();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        var asynchronous = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        using var subscription = client.ApplicationMessageReceived().ResolveTopicAliases().Subscribe(recorder);
        using var asynchronousSubscription = client.ObserveApplicationMessageReceived().ResolveTopicAliases().ToObservable().Subscribe(asynchronous);

        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(FirstTopic, 1));
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, 1));
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, Two));
        _ = await asynchronous.WaitForCountAsync(Three);

        await Assert.That(GetTopics(recorder)).IsEqualTo($"{FirstTopic} {FirstTopic} ");
        await Assert.That(GetTopics(asynchronous)).IsEqualTo($"{FirstTopic} {FirstTopic} ");
    }

    /// <summary>Verifies that repeated topics are replaced, that the limit is kept and that a new connection starts again.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PublishReplacesRepeatedTopicsAsync()
    {
        using var client = new ScriptedMqttClient();
        using var messages = new TestSignal<MqttApplicationMessage>();
        var recorder = new TopicStreamRecorder<MqttClientPublishResult>();
        using var subscription = client.PublishWithTopicAliases(messages, Two).Subscribe(recorder);

        foreach (var topic in new[] { FirstTopic, FirstTopic, SecondTopic, ThirdTopic, SecondTopic })
        {
            messages.OnNext(new() { Topic = topic });
        }

        messages.OnNext(new() { Topic = ThirdTopic, TopicAlias = Three });
        await client.RaiseConnectingAsync();
        messages.OnNext(new() { Topic = FirstTopic });
        await client.RaiseConnectedAsync(new() { TopicAliasMaximum = 1 });
        messages.OnNext(new() { Topic = SecondTopic });
        messages.OnNext(new() { Topic = SecondTopic });
        _ = await recorder.WaitForCountAsync(client.PublishedMessages.Count);

        string[] expected =
        [
            $"{FirstTopic}:1", ":1", $"{SecondTopic}:2", $"{ThirdTopic}:0", ":2", $"{ThirdTopic}:3", $"{FirstTopic}:0", $"{SecondTopic}:1", ":1",
        ];
        await Assert.That(client.PublishedMessages.ConvertAll(static message => $"{message.Topic}:{message.TopicAlias}")).IsEquivalentTo(expected);
    }

    /// <summary>Verifies that an alias is repeated with its topic until the broker accepted it.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RefusedPublishDoesNotDefineAliasAsync()
    {
        using var client = new ScriptedMqttClient();
        using var messages = new TestSignal<MqttApplicationMessage>();
        client.PublishHandler = (_, _) => Task.FromResult(new MqttClientPublishResult(
            0,
            client.PublishedMessages.Count == 1 ? MqttClientPublishReasonCode.QuotaExceeded : MqttClientPublishReasonCode.Success,
            string.Empty,
            []));
        using var subscription = client.PublishWithTopicAliases(messages, 1).Subscribe();

        for (var index = 0; index < Three; index++)
        {
            messages.OnNext(new() { Topic = FirstTopic });
        }

        await Assert.That(client.PublishedMessages.ConvertAll(static message => message.Topic)).IsEquivalentTo([FirstTopic, FirstTopic, string.Empty]);
    }

    /// <summary>Verifies that an aliased message keeps every other property and that the original stays unchanged.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task AliasedMessageKeepsPropertiesAsync()
    {
        using var client = new ScriptedMqttClient();
        using var messages = new TestSignal<MqttApplicationMessage>();
        using var subscription = client.PublishWithTopicAliases(messages, 1).Subscribe();
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(FirstTopic)
            .WithPayload("payload")
            .WithContentType("text/plain")
            .WithCorrelationData("correlation"u8.ToArray())
            .WithMessageExpiryInterval(Three)
            .WithPayloadFormatIndicator(MqttPayloadFormatIndicator.CharacterData)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.ExactlyOnce)
            .WithResponseTopic(SecondTopic)
            .WithRetainFlag()
            .WithSubscriptionIdentifier(1)
            .WithUserProperty("name", "value"u8.ToArray())
            .Build();
        message.Dup = true;

        messages.OnNext(message);
        var copy = client.PublishedMessages[0];

        await Assert.That(message.TopicAlias).IsEqualTo((ushort)0);
        await Assert.That(copy.TopicAlias).IsEqualTo((ushort)1);
        copy.TopicAlias = 0;
        foreach (var property in Array.FindAll(typeof(MqttApplicationMessage).GetProperties(), static property => property.CanRead))
        {
            await Assert.That(property.GetValue(copy)).IsEqualTo(property.GetValue(message)).Because(property.Name);
        }
    }

    /// <summary>Verifies that a real broker resolves the aliases and that the asynchronous form shares them.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task BrokerResolvesPublishedAliasesAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var (connection, _) = await broker.ConnectClientsAsync();
        var recorder = new TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs>();
        var subscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        broker.Server.ClientSubscribedTopicAsync += _ =>
        {
            subscribed.SetResult();
            return Task.CompletedTask;
        };
        using var received = new OpenSource<IMqttClient>(broker.ProbeClient).SubscribeToTopic(Filter).Subscribe(recorder);
        await subscribed.Task.WaitAsync(WaitLimit);
        using var messages = new TestSignal<MqttApplicationMessage>();
        using var subscription = broker.BridgeClient.PublishWithTopicAliases(messages, connection.TopicAliasMaximum).Subscribe();

        messages.OnNext(new() { Topic = FirstTopic });
        messages.OnNext(new() { Topic = FirstTopic });
        _ = await recorder.WaitForCountAsync(Two);
        using var asynchronousSubscription = broker.BridgeClient
            .ObservePublishWithTopicAliases(SignalAsync.Return(new MqttApplicationMessage { Topic = FirstTopic }), 0)
            .ToObservable()
            .Subscribe();
        _ = await recorder.WaitForCountAsync(Three);

        await Assert.That(connection.TopicAliasMaximum).IsGreaterThan((ushort)0);
        await Assert.That(GetTopics(recorder)).IsEqualTo($"{FirstTopic} {FirstTopic} {FirstTopic}");
        await Assert.That(broker.BridgeClient.IsConnected).IsTrue();
    }

    /// <summary>Verifies that a failed publish ends the result sequence.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailedPublishIsForwardedAsync()
    {
        using var client = new ScriptedMqttClient { PublishHandler = static (_, _) => throw new MqttClientNotConnectedException(), };
        using var messages = new TestSignal<MqttApplicationMessage>();
        var recorder = new TopicStreamRecorder<MqttClientPublishResult>();
        using var subscription = client.PublishWithTopicAliases(messages, 1).Subscribe(recorder);

        messages.OnNext(new() { Topic = FirstTopic });

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<MqttClientNotConnectedException>();
    }

    /// <summary>Joins the topics of the received messages.</summary>
    /// <param name="recorder">The recorder.</param>
    /// <returns>The topics.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static string GetTopics(TopicStreamRecorder<MqttApplicationMessageReceivedEventArgs> recorder) =>
        string.Join(' ', Array.ConvertAll(recorder.Values, static message => message.ApplicationMessage.Topic));

    /// <summary>Creates a received message with an alias.</summary>
    /// <param name="topic">The topic, which can be empty.</param>
    /// <param name="alias">The alias.</param>
    /// <returns>The received message.</returns>
    private static MqttApplicationMessageReceivedEventArgs CreateMessage(string topic, ushort alias) =>
        new("client", new() { Topic = topic, TopicAlias = alias }, new MqttPublishPacket { Topic = topic, TopicAlias = alias }, null);
}
