// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies operators that own a subscription when the broker is silent or the connection changes.</summary>
public sealed class ResponderConnectionTests
{
    /// <summary>The topic of the requests and of the retained messages.</summary>
    private const string Topic = "service/increment";

    /// <summary>The topic of the responses.</summary>
    private const string ResponseTopic = "client/answers";

    /// <summary>The topic alias of the messages.</summary>
    private const ushort Alias = 4;

    /// <summary>The number of connections in the reconnect test.</summary>
    private const int Two = 2;

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The time limit in the client options.</summary>
    private static readonly TimeSpan ClientTimeout = TimeSpan.FromMilliseconds(50);

    /// <summary>The payload of the messages.</summary>
    private static readonly byte[] Payload = [1];

    /// <summary>Verifies that a responder does not hold up a connection until the broker answers its subscription.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SilentBrokerDoesNotBlockTheConnectionAsync()
    {
        using var client = await CreateSilentClientAsync();
        var recorder = new TopicStreamRecorder<MqttRespondResult>();
        using var responder = client.Respond(Topic, EchoAsync).Subscribe(recorder);

        await client.RaiseConnectedAsync().WaitAsync(OperationTimeout);

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<MqttCommunicationTimedOutException>();
    }

    /// <summary>Verifies that a failure of a replaced connection does not end the responder.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task FailureOfAnOldConnectionIsIgnoredAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        client.SubscribeHandler = async (options, _) =>
        {
            if (client.SubscribeRequests.Count == 1)
            {
                await client.DropConnectionAsync(true);
                client.SetConnected(true);
                await client.RaiseConnectedAsync();
                throw new MqttCommunicationException("The connection was lost.");
            }

            return new(0, [new(options.TopicFilters[0], MqttClientSubscribeResultCode.GrantedQoS0)], string.Empty, []);
        };
        var recorder = new TopicStreamRecorder<MqttRespondResult>();
        using var responder = client.Respond(Topic, EchoAsync).Subscribe(recorder);

        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(Topic, 0, false));

        await Assert.That(recorder.HasError).IsFalse();
        await Assert.That((await recorder.WaitForCountAsync(1))[0].IsSuccess).IsTrue();
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Two);
    }

    /// <summary>Verifies that reading retained messages fails when the broker does not answer the subscription.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SilentBrokerEndsTheRetainedMessageReadAsync()
    {
        using var client = await CreateSilentClientAsync();

        await Assert.That(async () => await client.GetRetainedMessages(Topic, OperationTimeout).FirstAsync(OperationTimeout))
            .Throws<MqttCommunicationTimedOutException>();
    }

    /// <summary>Verifies that a responder answers requests that carry only a topic alias.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ResponderAnswersAliasedRequestsAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        var recorder = new TopicStreamRecorder<MqttRespondResult>();
        using var responder = client.Respond(Topic, EchoAsync).Subscribe(recorder);

        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(Topic, Alias, false));
        await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, Alias, false));

        await Assert.That((await recorder.WaitForCountAsync(Two)).Length).IsEqualTo(Two);
    }

    /// <summary>Verifies that a request receives a response that carries only a topic alias.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RequestReceivesAliasedResponseAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        client.PublishHandler = async (message, _) =>
        {
            var topic = client.PublishedMessages.Count == 1 ? ResponseTopic : string.Empty;
            await client.RaiseApplicationMessageReceivedAsync(CreateMessage(topic, Alias, false, message.CorrelationData));
            return new(0, MqttClientPublishReasonCode.Success, string.Empty, []);
        };
        var options = new MqttRequestOptions { ResponseTopic = ResponseTopic, Timeout = OperationTimeout };

        for (var request = 0; request < Two; request++)
        {
            var response = await client.Request(new() { Topic = Topic }, options).FirstAsync(OperationTimeout);
            await Assert.That(response.Topic).IsEqualTo(ResponseTopic);
        }
    }

    /// <summary>Verifies that retained messages that carry only a topic alias are collected.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RetainedMessagesWithAnAliasAreCollectedAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        client.SubscribeHandler = async (options, _) =>
        {
            await client.RaiseApplicationMessageReceivedAsync(CreateMessage(Topic, Alias, true));
            await client.RaiseApplicationMessageReceivedAsync(CreateMessage(string.Empty, Alias, true));
            return new(0, [new(options.TopicFilters[0], MqttClientSubscribeResultCode.GrantedQoS0)], string.Empty, []);
        };

        var messages = await client.GetRetainedMessages(Topic, ClientTimeout).FirstAsync(OperationTimeout);

        await Assert.That(messages.Count).IsEqualTo(Two);
    }

    /// <summary>Creates a connected client whose broker never answers a subscription.</summary>
    /// <returns>The client.</returns>
    private static async Task<ScriptedMqttClient> CreateSilentClientAsync()
    {
        var client = new ScriptedMqttClient
        {
            SubscribeHandler = static async (_, cancellationToken) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                throw new InvalidOperationException("The wait ended without a cancellation.");
            },
        };
        _ = await client.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1").WithTimeout(ClientTimeout).Build());
        return client;
    }

    /// <summary>Answers a request with its own payload.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">A token that is not used.</param>
    /// <returns>The response.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<MqttApplicationMessage> EchoAsync(MqttApplicationMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new MqttApplicationMessage { Payload = request.Payload });

    /// <summary>Creates a received message.</summary>
    /// <param name="topic">The topic, which is empty when the message carries only an alias.</param>
    /// <param name="alias">The topic alias.</param>
    /// <param name="isRetained">Whether the message was retained.</param>
    /// <returns>The event data.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessageReceivedEventArgs CreateMessage(string topic, ushort alias, bool isRetained) =>
        CreateMessage(topic, alias, isRetained, null);

    /// <summary>Creates a received message.</summary>
    /// <param name="topic">The topic, which is empty when the message carries only an alias.</param>
    /// <param name="alias">The topic alias.</param>
    /// <param name="isRetained">Whether the message was retained.</param>
    /// <param name="correlationData">The correlation data.</param>
    /// <returns>The event data.</returns>
    private static MqttApplicationMessageReceivedEventArgs CreateMessage(
        string topic,
        ushort alias,
        bool isRetained,
        byte[]? correlationData)
    {
        var message = new MqttApplicationMessage
        {
            Topic = topic,
            TopicAlias = alias,
            Retain = isRetained,
            ResponseTopic = ResponseTopic,
            CorrelationData = correlationData,
            Payload = new(Payload),
            QualityOfServiceLevel = MqttQualityOfServiceLevel.AtMostOnce,
        };
        return new("client", message, new() { Topic = topic }, static (_, _) => Task.CompletedTask);
    }
}
