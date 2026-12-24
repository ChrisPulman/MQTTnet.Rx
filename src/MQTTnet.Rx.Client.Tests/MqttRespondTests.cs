// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Exceptions;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the answering side of MQTT 5 request and response.</summary>
public sealed class MqttRespondTests
{
    /// <summary>The filter of the request topics.</summary>
    private const string Filter = "service/#";

    /// <summary>The topic of the sample requests.</summary>
    private const string RequestTopic = "service/increment";

    /// <summary>The response topic of the scripted requests.</summary>
    private const string ResponseTopic = "client/answers";

    /// <summary>The number of concurrent requests in the live test.</summary>
    private const int ConcurrentRequests = 5;

    /// <summary>The number of requests in the failure test.</summary>
    private const int HandledRequests = 3;

    /// <summary>The number of connections in the reconnect test.</summary>
    private const int Connections = 2;

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies concurrent requests between two clients of a real broker.</summary>
    /// <param name="surface">The way to call the operations.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MethodDataSource(typeof(ClientSurfaces), nameof(ClientSurfaces.All))]
    public async Task RequestsAreAnsweredThroughBrokerAsync(ClientSurface surface)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var results = new List<MqttRespondResult>();
        using var responder = await broker.SubscribeWhenReadyAsync(
            Filter,
            () => Respond(broker.BridgeClient, surface).Subscribe(result =>
            {
                results.Add(result);
                if (results.Count == ConcurrentRequests)
                {
                    answered.SetResult();
                }
            }));

        var requests = new List<Task<MqttApplicationMessage>>();
        for (var value = 0; value < ConcurrentRequests; value++)
        {
            var request = new MqttApplicationMessageBuilder()
                .WithTopic(RequestTopic)
                .WithPayload(value.ToString(CultureInfo.InvariantCulture))
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
                .Build();
            requests.Add(Request(broker.ProbeClient, surface, request).FirstAsync(Timeout));
        }

        var responses = await Task.WhenAll(requests);
        for (var value = 0; value < ConcurrentRequests; value++)
        {
            await Assert.That(responses[value].ConvertPayloadToString()).IsEqualTo((value + 1).ToString(CultureInfo.InvariantCulture));
        }

        await answered.Task.WaitAsync(Timeout);
        await Assert.That(results.TrueForAll(static result => result.IsSuccess)).IsTrue();
    }

    /// <summary>Verifies the response is addressed to the requester and keeps the content of the handler.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RespondAddressesResponseAsync()
    {
        using var client = CreateConnectedClient();
        var results = new List<MqttRespondResult>();
        using var responder = client.Respond(Filter, IncrementAsync, MqttQualityOfServiceLevel.ExactlyOnce).Subscribe(results.Add);
        var request = CreateRequest("1");
        await client.RaiseApplicationMessageReceivedAsync(Receive(request));

        await Assert.That(client.SubscribeRequests[0].TopicFilters[0].QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
        var response = client.PublishedMessages[0];
        await Assert.That(response.Topic).IsEqualTo(ResponseTopic);
        await Assert.That(response.ResponseTopic).IsNull();
        await Assert.That(response.CorrelationData).IsSameReferenceAs(request.CorrelationData);
        await Assert.That(response.ConvertPayloadToString()).IsEqualTo("2");
        await Assert.That(results[0].Request).IsSameReferenceAs(request);
        await Assert.That(results[0].Response).IsSameReferenceAs(response);
        await Assert.That(results[0].PublishResult).IsNotNull();
        await Assert.That(results[0].Error).IsNull();
    }

    /// <summary>Verifies one failed request does not end the responder.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RespondReportsFailuresAndContinuesAsync()
    {
        using var client = CreateConnectedClient();
        client.PublishHandler = static (message, _) => message.ConvertPayloadToString() == "3"
            ? throw new MqttCommunicationException("link lost")
            : Task.FromResult(new MqttClientPublishResult(1, MqttClientPublishReasonCode.QuotaExceeded, string.Empty, []));
        var results = new List<MqttRespondResult>();
        using var responder = client.Respond(Filter, IncrementAsync).Subscribe(results.Add);
        await client.RaiseApplicationMessageReceivedAsync(Receive(CreateRequest("text")));
        await client.RaiseApplicationMessageReceivedAsync(Receive(CreateRequest("2")));
        await client.RaiseApplicationMessageReceivedAsync(Receive(CreateRequest("3")));

        await Assert.That(results.Count).IsEqualTo(HandledRequests);
        await Assert.That(results.Exists(static result => result.IsSuccess)).IsFalse();
        await Assert.That(results[0].Error).IsTypeOf<FormatException>();
        await Assert.That(results[0].Response).IsNull();
        await Assert.That(results[1].Error).IsTypeOf<MqttCommunicationException>();
        await Assert.That(results[1].PublishResult).IsNull();
        await Assert.That(results[2].Error).IsNull();
        await Assert.That(results[2].PublishResult!.ReasonCode).IsEqualTo(MqttClientPublishReasonCode.QuotaExceeded);
    }

    /// <summary>Verifies messages that expect no answer are ignored.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RespondIgnoresOtherMessagesAsync()
    {
        using var client = CreateConnectedClient();
        var results = new List<MqttRespondResult>();
        using var responder = client.Respond(Filter, IncrementAsync).Subscribe(results.Add);
        await client.RaiseApplicationMessageReceivedAsync(Receive(new() { Topic = RequestTopic }));
        await client.RaiseApplicationMessageReceivedAsync(Receive(new() { Topic = "other", ResponseTopic = ResponseTopic }));

        await Assert.That(results).IsEmpty();
        await Assert.That(client.PublishedMessages).IsEmpty();
    }

    /// <summary>Verifies a slow request does not delay another request.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RespondHandlesRequestsConcurrentlyAsync()
    {
        using var client = CreateConnectedClient();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var results = new List<MqttRespondResult>();
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var responder = client.Respond(
            Filter,
            async (request, _) =>
            {
                if (request.ConvertPayloadToString() == "slow")
                {
                    await release.Task;
                }

                return request;
            }).Subscribe(result =>
            {
                results.Add(result);
                if (results.Count == 2)
                {
                    finished.SetResult();
                }
            });
        await client.RaiseApplicationMessageReceivedAsync(Receive(CreateRequest("slow")));
        await client.RaiseApplicationMessageReceivedAsync(Receive(CreateRequest("fast")));
        await Assert.That(results.Count).IsEqualTo(1);
        release.SetResult();
        await finished.Task.WaitAsync(Timeout);

        await Assert.That(results[0].Request.ConvertPayloadToString()).IsEqualTo("fast");
        await Assert.That(results[1].Request.ConvertPayloadToString()).IsEqualTo("slow");
    }

    /// <summary>Verifies the responder subscribes on each connection and tolerates a lost one.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RespondSubscribesOnEachConnectionAsync()
    {
        using var client = new ScriptedMqttClient();
        var failures = new List<Exception>();
        using var responder = client.Respond(Filter, IncrementAsync).Subscribe(static _ => { }, failures.Add);
        await Assert.That(client.SubscribeRequests).IsEmpty();

        client.SubscribeHandler = static (_, _) => throw new MqttClientNotConnectedException();
        await client.RaiseConnectedAsync();
        client.SubscribeHandler = null;
        client.SetConnected(true);
        await client.RaiseConnectedAsync();

        await Assert.That(failures).IsEmpty();
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(Connections);
    }

    /// <summary>Verifies a refused subscription ends the sequence with an error.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RespondReportsRefusedSubscriptionAsync()
    {
        using var client = CreateConnectedClient();
        client.SubscribeHandler = static (options, _) => Task.FromResult(new MqttClientSubscribeResult(
            1,
            [new(options.TopicFilters[0], MqttClientSubscribeResultCode.TopicFilterInvalid)],
            string.Empty,
            []));

        await Assert.That(async () => await client.Respond(Filter, IncrementAsync).FirstAsync(Timeout))
            .Throws<MqttSubscriptionRejectedException>();
    }

    /// <summary>Verifies disposal cancels the handler, unsubscribes and reports nothing more.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DisposingResponderStopsWorkAsync()
    {
        using var client = CreateConnectedClient();
        var subscribed = new TaskCompletionSource<MqttClientSubscribeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = (_, cancellationToken) => subscribed.Task.WaitAsync(cancellationToken);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var results = new List<MqttRespondResult>();
        var failures = new List<Exception>();
        var responder = client.Respond(
            Filter,
            async (request, cancellationToken) =>
            {
                try
                {
                    await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
                    return request;
                }
                finally
                {
                    cancelled.SetResult();
                }
            }).Subscribe(results.Add, failures.Add);
        await client.RaiseApplicationMessageReceivedAsync(Receive(CreateRequest("1")));
        responder.Dispose();
        await cancelled.Task.WaitAsync(Timeout);
        await client.RaiseConnectedAsync();
        await client.RaiseApplicationMessageReceivedAsync(Receive(CreateRequest("2")));

        await Assert.That(results).IsEmpty();
        await Assert.That(failures).IsEmpty();
        await Assert.That(client.SubscribeRequests.Count).IsEqualTo(1);
        await Assert.That(client.UnsubscribeRequests[0].TopicFilters).Contains(Filter);
    }

    /// <summary>Verifies a client sequence starts one responder for each client.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ClientSequenceFollowsClientAsync(bool asynchronous)
    {
        using var first = CreateConnectedClient();
        using var second = CreateConnectedClient();
        using var clients = new TestSignal<IMqttClient>();
        using var responder = (asynchronous
            ? clients.ToSignal().Respond(Filter, IncrementAsync).ToObservable()
            : clients.Respond(Filter, IncrementAsync)).Subscribe();
        clients.OnNext(first);
        clients.OnNext(first);
        await Assert.That(first.SubscribeRequests.Count).IsEqualTo(1);
        await Assert.That(first.UnsubscribeRequests).IsEmpty();
        clients.OnNext(second);

        await Assert.That(first.UnsubscribeRequests.Count).IsEqualTo(1);
        await Assert.That(second.SubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies missing and invalid arguments are rejected before any traffic.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RespondRejectsInvalidArgumentsAsync()
    {
        using var client = new ScriptedMqttClient();

        await Assert.That(static () => ((IMqttClient)null!).Respond(Filter, IncrementAsync)).Throws<ArgumentNullException>();
        await Assert.That(() => client.Respond(Filter, null!)).Throws<ArgumentNullException>();
        await Assert.That(() => client.Respond("a/#/b", IncrementAsync)).Throws<MqttProtocolViolationException>();
    }

    /// <summary>Starts a responder in one of the supported ways.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="surface">The way to call the operation.</param>
    /// <returns>The outcomes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The way is unknown.</exception>
    private static IObservable<MqttRespondResult> Respond(IMqttClient client, ClientSurface surface) => surface switch
    {
        ClientSurface.Client => client.Respond(Filter, IncrementAsync),
        ClientSurface.AsyncClient => client.ObserveRespond(Filter, IncrementAsync).ToObservable(),
        ClientSurface.Sequence => Signal.Emit(client).Respond(Filter, IncrementAsync),
        ClientSurface.AsyncSequence => Signal.Emit(client).ToSignal().Respond(Filter, IncrementAsync).ToObservable(),
        ClientSurface.Resilient => ClientSurfaces.WrapResilient(client).Respond(Filter, IncrementAsync),
        ClientSurface.AsyncResilient => ClientSurfaces.WrapResilient(client).ObserveRespond(Filter, IncrementAsync).ToObservable(),
        ClientSurface.ResilientSequence => Signal.Emit(ClientSurfaces.WrapResilient(client)).Respond(Filter, IncrementAsync),
        ClientSurface.AsyncResilientSequence => Signal.Emit(ClientSurfaces.WrapResilient(client)).ToSignal().Respond(Filter, IncrementAsync).ToObservable(),
        _ => throw new ArgumentOutOfRangeException(nameof(surface)),
    };

    /// <summary>Sends a request in one of the supported ways.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="surface">The way to call the operation.</param>
    /// <param name="request">The request.</param>
    /// <returns>The response.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The way is unknown.</exception>
    private static IObservable<MqttApplicationMessage> Request(IMqttClient client, ClientSurface surface, MqttApplicationMessage request) => surface switch
    {
        ClientSurface.Client => client.Request(request),
        ClientSurface.AsyncClient => client.ObserveRequest(request).ToObservable(),
        ClientSurface.Sequence => Signal.Emit(client).Request(request),
        ClientSurface.AsyncSequence => Signal.Emit(client).ToSignal().Request(request).ToObservable(),
        ClientSurface.Resilient => ClientSurfaces.WrapResilient(client).Request(request),
        ClientSurface.AsyncResilient => ClientSurfaces.WrapResilient(client).ObserveRequest(request).ToObservable(),
        ClientSurface.ResilientSequence => Signal.Emit(ClientSurfaces.WrapResilient(client)).Request(request),
        ClientSurface.AsyncResilientSequence => Signal.Emit(ClientSurfaces.WrapResilient(client)).ToSignal().Request(request).ToObservable(),
        _ => throw new ArgumentOutOfRangeException(nameof(surface)),
    };

    /// <summary>Creates a scripted client that is already connected.</summary>
    /// <returns>The client.</returns>
    private static ScriptedMqttClient CreateConnectedClient()
    {
        var client = new ScriptedMqttClient();
        client.SetConnected(true);
        return client;
    }

    /// <summary>Answers a number with the next number.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The token that cancels the work.</param>
    /// <returns>The response.</returns>
    private static async Task<MqttApplicationMessage> IncrementAsync(MqttApplicationMessage request, CancellationToken cancellationToken)
    {
        await Task.CompletedTask.WaitAsync(cancellationToken);
        var value = int.Parse(request.ConvertPayloadToString(), CultureInfo.InvariantCulture) + 1;
        return new() { Payload = new(System.Text.Encoding.UTF8.GetBytes(value.ToString(CultureInfo.InvariantCulture))) };
    }

    /// <summary>Creates a request message.</summary>
    /// <param name="payload">The payload text.</param>
    /// <returns>The request.</returns>
    private static MqttApplicationMessage CreateRequest(string payload) => new()
    {
        Topic = RequestTopic,
        ResponseTopic = ResponseTopic,
        CorrelationData = [1],
        Payload = new(System.Text.Encoding.UTF8.GetBytes(payload)),
    };

    /// <summary>Creates a received message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The received message.</returns>
    private static MqttApplicationMessageReceivedEventArgs Receive(MqttApplicationMessage message) =>
        new("client", message, new MqttPublishPacket(), static (_, _) => Task.CompletedTask);
}
