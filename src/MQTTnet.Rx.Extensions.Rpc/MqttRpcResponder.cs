// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MQTTnet.Exceptions;
using MQTTnet.Packets;
using MQTTnet.Protocol;
#if REACTIVE_SHIM
using MQTTnet.Rx.Extensions.Reactive;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
namespace MQTTnet.Rx.Extensions.Rpc;
#endif

/// <summary>Answers the requests of one RPC method in the order in which they arrive.</summary>
/// <param name="client">The client that receives requests and sends responses.</param>
/// <param name="methodName">The RPC method name.</param>
/// <param name="handler">Creates the response payload of a request.</param>
/// <param name="qualityOfServiceLevel">The quality of service of the subscription and the responses.</param>
/// <remarks>
/// Received requests are queued, because the client does not deliver further messages while a message handler runs. The
/// request handler can therefore use the same client, including for its own RPC requests.
/// </remarks>
internal sealed class MqttRpcResponder(
    IMqttClient client,
    string methodName,
    Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler,
    MqttQualityOfServiceLevel qualityOfServiceLevel)
{
    /// <summary>The first and the second level of every request topic.</summary>
    private const string RequestTopicPrefix = "MQTTnet.RPC/+/";

    /// <summary>The last level of a response topic when the request does not name one.</summary>
    private const string ResponseTopicSuffix = "/response";

    /// <summary>Queues the requests that are not handled yet.</summary>
    private readonly Channel<MqttRpcRequest> _requests = System.Threading.Channels.Channel.CreateUnbounded<MqttRpcRequest>();

    /// <summary>Starts queueing requests.</summary>
    /// <param name="cancellationToken">Cancels subscribing.</param>
    /// <returns>The broker subscription.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task<MqttMessageSubscription> SubscribeAsync(CancellationToken cancellationToken) =>
        MqttMessageSubscription.StartAsync(
            client,
            new MqttTopicFilter { Topic = RequestTopicPrefix + methodName, QualityOfServiceLevel = qualityOfServiceLevel },
            QueueAsync,
            cancellationToken);

    /// <summary>Waits for the next request and handles it.</summary>
    /// <param name="cancellationToken">Cancels waiting and the running request handler.</param>
    /// <returns>The handled request.</returns>
    internal async ValueTask<MqttRpcHandledRequest> HandleNextAsync(CancellationToken cancellationToken)
    {
        var request = await _requests.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        return await HandleAsync(request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Describes a response that the broker refused.</summary>
    /// <param name="result">The answer of the broker.</param>
    /// <returns>The failure.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttCommunicationException CreateRefusal(MqttClientPublishResult result) =>
        new($"The broker refused the RPC response: {result.ReasonCode}.");

    /// <summary>Queues a received request.</summary>
    /// <param name="message">The received message.</param>
    /// <returns>A value task that represents the asynchronous operation.</returns>
    private ValueTask QueueAsync(MqttApplicationMessage message)
    {
        var responseTopic = string.IsNullOrEmpty(message.ResponseTopic)
            ? message.Topic + ResponseTopicSuffix
            : message.ResponseTopic;
        return _requests.Writer.WriteAsync(
            new(methodName, message.Payload.ToArray(), responseTopic, message.CorrelationData),
            CancellationToken.None);
    }

    /// <summary>Handles one request and sends its response.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the request handler.</param>
    /// <returns>The outcome.</returns>
    private async Task<MqttRpcHandledRequest> HandleAsync(MqttRpcRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var payload = await handler(request, cancellationToken).ConfigureAwait(false);
            var response = new MqttApplicationMessageBuilder()
                .WithTopic(request.ResponseTopic)
                .WithPayload(payload)
                .WithCorrelationData(request.CorrelationData)
                .WithQualityOfServiceLevel(qualityOfServiceLevel)
                .Build();
            var result = await client.PublishAsync(response, cancellationToken).ConfigureAwait(false);
            return new(request, result.IsSuccess ? null : CreateRefusal(result));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(request, exception);
        }
    }
}
