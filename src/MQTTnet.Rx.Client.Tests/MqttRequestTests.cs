// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the requesting side of MQTT 5 request and response.</summary>
public sealed class MqttRequestTests
{
    /// <summary>The topic of the sample requests.</summary>
    private const string RequestTopic = "service/add";

    /// <summary>The fixed response topic of the sample requests.</summary>
    private const string ResponseTopic = "client/answers";

    /// <summary>The number of random bytes that identify a request.</summary>
    private const int CorrelationDataLength = 16;

    /// <summary>The lifetime of the sample request.</summary>
    private const uint MessageExpirySeconds = 5;

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The wait for a response in the timeout tests.</summary>
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromMinutes(1);

    /// <summary>Verifies the request carries a new response topic and correlation data and emits the matching response.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RequestEmitsMatchingResponseAsync(bool asynchronous)
    {
        using var client = new ScriptedMqttClient();
        var request = new MqttApplicationMessage
        {
            Topic = RequestTopic,
            Payload = new("2+3"u8.ToArray()),
            ContentType = "text/plain",
            MessageExpiryInterval = MessageExpirySeconds,
            UserProperties = [new("unit", "none"u8.ToArray())],
        };
        client.PublishHandler = async (message, _) =>
        {
            await client.RaiseApplicationMessageReceivedAsync(Receive(RequestTopic, message.CorrelationData, "other topic"));
            await client.RaiseApplicationMessageReceivedAsync(Receive(message.ResponseTopic, null, "no correlation"));
            await client.RaiseApplicationMessageReceivedAsync(Receive(message.ResponseTopic, [1], "other request"));
            await client.RaiseApplicationMessageReceivedAsync(Receive(message.ResponseTopic, message.CorrelationData, "5"));
            await client.RaiseApplicationMessageReceivedAsync(Receive(message.ResponseTopic, message.CorrelationData, "late"));
            return Published(MqttClientPublishReasonCode.Success);
        };

        var response = await (asynchronous
            ? client.ObserveRequest(request).ToObservable()
            : client.Request(request)).FirstAsync(Timeout);

        await Assert.That(response.ConvertPayloadToString()).IsEqualTo("5");
        var published = client.PublishedMessages[0];
        await Assert.That(published.Topic).IsEqualTo(RequestTopic);
        await Assert.That(published.ResponseTopic).StartsWith("mqttnet-rx/response/");
        await Assert.That(published.CorrelationData!.Length).IsEqualTo(CorrelationDataLength);
        await Assert.That(published.ConvertPayloadToString()).IsEqualTo("2+3");
        await Assert.That(published.ContentType).IsEqualTo(request.ContentType);
        await Assert.That(published.MessageExpiryInterval).IsEqualTo(request.MessageExpiryInterval);
        await Assert.That(published.UserProperties).IsSameReferenceAs(request.UserProperties);
        await Assert.That(request.ResponseTopic).IsNull();
        await Assert.That(request.CorrelationData).IsNull();
        var filter = client.SubscribeRequests[0].TopicFilters[0];
        await Assert.That(filter.Topic).IsEqualTo(published.ResponseTopic);
        await Assert.That(filter.QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.AtLeastOnce);
        await Assert.That(client.UnsubscribeRequests[0].TopicFilters).Contains(published.ResponseTopic);
    }

    /// <summary>Verifies the options select the response topic, its quality of service and the correlation data.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RequestKeepsExplicitResponseTopicSubscribedAsync()
    {
        using var client = new ScriptedMqttClient();
        client.PublishHandler = async (message, _) =>
        {
            await client.RaiseApplicationMessageReceivedAsync(Receive(message.ResponseTopic, message.CorrelationData, "done"));
            return Published(MqttClientPublishReasonCode.Success);
        };
        var options = new MqttRequestOptions { ResponseTopic = ResponseTopic, ResponseQualityOfServiceLevel = MqttQualityOfServiceLevel.ExactlyOnce };
        byte[] correlationData = [1, 2, 3];

        _ = await client.Request(new() { Topic = RequestTopic, CorrelationData = correlationData }, options).FirstAsync(Timeout);

        await Assert.That(client.PublishedMessages[0].ResponseTopic).IsEqualTo(ResponseTopic);
        await Assert.That(client.PublishedMessages[0].CorrelationData).IsSameReferenceAs(correlationData);
        await Assert.That(client.SubscribeRequests[0].TopicFilters[0].QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
        await Assert.That(client.UnsubscribeRequests).IsEmpty();
    }

    /// <summary>Verifies a missing response ends with a timeout that names the likely cause.</summary>
    /// <param name="reasonCode">The answer of the broker to the request.</param>
    /// <param name="cause">The expected cause.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(MqttClientPublishReasonCode.Success, "No response arrived")]
    [Arguments(MqttClientPublishReasonCode.NoMatchingSubscribers, "The broker found no subscriber")]
    public async Task RequestTimesOutAsync(MqttClientPublishReasonCode reasonCode, string cause)
    {
        using var client = new ScriptedMqttClient { PublishHandler = (_, _) => Task.FromResult(Published(reasonCode)) };
        using var clock = new AdvanceableTimeProvider();
        var response = client.Request(
            new() { Topic = RequestTopic },
            new MqttRequestOptions { Timeout = ResponseTimeout, TimeProvider = clock, ResponseTopicPrefix = "answers/" }).FirstAsync(Timeout);
        await clock.WaitForTimerAsync(Timeout);
        clock.Advance(ResponseTimeout);

        var exception = await Assert.That(async () => await response).Throws<TimeoutException>();
        await Assert.That(exception!.Message).StartsWith(cause);
        await Assert.That(client.PublishedMessages[0].ResponseTopic).StartsWith("answers/");
        await Assert.That(client.PublishedMessages[0].ResponseTopic).DoesNotContain("//");
        await Assert.That(client.UnsubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies refusals of the broker reach the caller at once.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RequestReportsRefusalsAsync()
    {
        using var unsubscribable = new ScriptedMqttClient
        {
            SubscribeHandler = static (options, _) => Task.FromResult(new MqttClientSubscribeResult(
                1,
                [new(options.TopicFilters[0], MqttClientSubscribeResultCode.NotAuthorized)],
                string.Empty,
                [])),
        };
        using var unpublishable = new ScriptedMqttClient { PublishHandler = static (_, _) => Task.FromResult(Published(MqttClientPublishReasonCode.NotAuthorized)) };

        await Assert.That(async () => await unsubscribable.Request(new() { Topic = RequestTopic }).FirstAsync(Timeout))
            .Throws<MqttSubscriptionRejectedException>();
        await Assert.That(unsubscribable.PublishedMessages).IsEmpty();
        var exception = await Assert.That(async () => await unpublishable.Request(new() { Topic = RequestTopic }).FirstAsync(Timeout))
            .Throws<MqttCommunicationException>();
        await Assert.That(exception!.Message).Contains(nameof(MqttClientPublishReasonCode.NotAuthorized));
    }

    /// <summary>Verifies disposal cancels the wait and removes the temporary subscription, even when the broker is gone.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DisposingRequestRemovesSubscriptionAsync()
    {
        var unsubscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<MqttClientUnsubscribeResult> FailAsync()
        {
            unsubscribed.SetResult();
            throw new MqttClientNotConnectedException();
        }

        using var client = new ScriptedMqttClient { UnsubscribeHandler = (_, _) => FailAsync() };
        var failures = new List<Exception>();
        var subscription = client.Request(new() { Topic = RequestTopic }).Subscribe(static _ => { }, failures.Add);
        subscription.Dispose();
        await unsubscribed.Task.WaitAsync(Timeout);

        await Assert.That(client.UnsubscribeRequests.Count).IsEqualTo(1);
        await Assert.That(failures).IsEmpty();
    }

    /// <summary>Verifies missing and invalid arguments are rejected before any traffic.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RequestRejectsInvalidArgumentsAsync()
    {
        using var client = new ScriptedMqttClient();
        var request = new MqttApplicationMessage { Topic = RequestTopic };

        await Assert.That(() => client.Request(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => client.ObserveRequest(request, null!)).Throws<ArgumentNullException>();
        await Assert.That(() => ((IMqttClient)null!).Request(request)).Throws<ArgumentNullException>();
        await Assert.That(() => client.Request(request, new MqttRequestOptions { ResponseTopic = "answers/#" }))
            .Throws<MqttProtocolViolationException>();
        await Assert.That(() => client.Request(request, new MqttRequestOptions { ResponseTopicPrefix = "answers/+" }))
            .Throws<MqttProtocolViolationException>();
    }

    /// <summary>Creates a publish result.</summary>
    /// <param name="reasonCode">The reason code.</param>
    /// <returns>The publish result.</returns>
    private static MqttClientPublishResult Published(MqttClientPublishReasonCode reasonCode) => new(1, reasonCode, string.Empty, []);

    /// <summary>Creates a received message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="correlationData">The correlation data.</param>
    /// <param name="payload">The payload text.</param>
    /// <returns>The received message.</returns>
    private static MqttApplicationMessageReceivedEventArgs Receive(string topic, byte[]? correlationData, string payload) =>
        new(
            "client",
            new() { Topic = topic, CorrelationData = correlationData, Payload = new(System.Text.Encoding.UTF8.GetBytes(payload)) },
            new(),
            static (_, _) => Task.CompletedTask);
}
