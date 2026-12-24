// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using MQTTnet.Exceptions;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Runs MQTT 5 request and response exchanges.</summary>
internal static class MqttRequestExchange
{
    /// <summary>The number of random bytes that identify a request.</summary>
    private const int CorrelationDataLength = 16;

    /// <summary>Publishes a request and waits for its response.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="request">The request message.</param>
    /// <param name="options">The request options.</param>
    /// <param name="cancellationToken">The token that cancels the exchange.</param>
    /// <returns>The response message.</returns>
    /// <exception cref="TimeoutException">No response arrived in time.</exception>
    /// <exception cref="MqttCommunicationException">The broker refused the subscription or the request.</exception>
    internal static async Task<MqttApplicationMessage> SendAsync(
        IMqttClient client,
        MqttApplicationMessage request,
        MqttRequestOptions options,
        CancellationToken cancellationToken)
    {
        var responseTopic = options.ResponseTopic ?? $"{options.ResponseTopicPrefix.TrimEnd('/')}/{Guid.NewGuid():N}";
        var correlationData = request.CorrelationData ?? RandomNumberGenerator.GetBytes(CorrelationDataLength);
        var response = new TaskCompletionSource<MqttApplicationMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var aliases = TopicAliasResolver.For(client);
        var status = "No response arrived";

        Task OnMessage(MqttApplicationMessageReceivedEventArgs args)
        {
            var message = aliases.Resolve(args).ApplicationMessage;
            if (message.Topic == responseTopic && correlationData.AsSpan().SequenceEqual(message.CorrelationData))
            {
                _ = response.TrySetResult(message);
            }

            return Task.CompletedTask;
        }

        using var timeout = new CancellationTokenSource(TimerLimits.Limit(options.Timeout), options.TimeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        client.ApplicationMessageReceivedAsync += OnMessage;
        try
        {
            await MqttTopicSubscriptions.SubscribeAsync(
                client,
                new() { TopicFilters = [new() { Topic = responseTopic, QualityOfServiceLevel = options.ResponseQualityOfServiceLevel }] },
                linked.Token).ConfigureAwait(false);
            var result = await client.PublishAsync(
                Address(request, request.Topic, responseTopic, correlationData),
                linked.Token).ConfigureAwait(false);
            status = result.ReasonCode switch
            {
                MqttClientPublishReasonCode.Success => status,
                MqttClientPublishReasonCode.NoMatchingSubscribers => "The broker found no subscriber for the request and no response arrived",
                _ => throw new MqttCommunicationException($"The broker refused the request: {result.ReasonCode} {result.ReasonString}"),
            };
            return await response.Task.WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"{status} on '{responseTopic}' within {options.Timeout}.", exception);
        }
        finally
        {
            client.ApplicationMessageReceivedAsync -= OnMessage;
            if (options.ResponseTopic is null)
            {
                _ = MqttTopicSubscriptions.UnsubscribeQuietlyAsync(client, responseTopic);
            }
        }
    }

    /// <summary>Copies a message to another address, so that the message of the caller stays unchanged.</summary>
    /// <param name="message">The message to copy.</param>
    /// <param name="topic">The topic of the copy.</param>
    /// <param name="responseTopic">The response topic of the copy.</param>
    /// <param name="correlationData">The correlation data of the copy.</param>
    /// <returns>The copy.</returns>
    internal static MqttApplicationMessage Address(
        MqttApplicationMessage message,
        string topic,
        string? responseTopic,
        byte[]? correlationData) =>
        new()
        {
            Topic = topic,
            ResponseTopic = responseTopic,
            CorrelationData = correlationData,
            Payload = message.Payload,
            QualityOfServiceLevel = message.QualityOfServiceLevel,
            Retain = message.Retain,
            ContentType = message.ContentType,
            PayloadFormatIndicator = message.PayloadFormatIndicator,
            MessageExpiryInterval = message.MessageExpiryInterval,
            UserProperties = message.UserProperties,
        };
}
