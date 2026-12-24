// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Answers MQTT 5 requests for one topic filter and keeps the subscription across reconnects.</summary>
internal sealed class MqttResponder : IDisposable
{
    /// <summary>The MQTT client.</summary>
    private readonly IMqttClient _client;

    /// <summary>Restores the topics of messages that carry only an alias.</summary>
    private readonly TopicAliasResolver _aliases;

    /// <summary>The filter of the request topics.</summary>
    private readonly MqttTopicFilter _topicFilter;

    /// <summary>Creates the response for a request.</summary>
    private readonly Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> _handler;

    /// <summary>The observer that receives the outcome of each request.</summary>
    private readonly IObserver<MqttRespondResult> _observer;

    /// <summary>Serializes notifications, because requests are handled concurrently.</summary>
    private readonly Lock _gate = new();

    /// <summary>Cancels running handlers on disposal.</summary>
    private readonly CancellationTokenSource _cancellation = new();

    /// <summary>The token of <see cref="_cancellation"/>, which stays usable after disposal.</summary>
    private readonly CancellationToken _stopping;

    /// <summary>Initializes a new instance of the <see cref="MqttResponder"/> class and starts to answer requests.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="topicFilter">The filter of the request topics.</param>
    /// <param name="handler">Creates the response for a request.</param>
    /// <param name="observer">The observer that receives the outcome of each request.</param>
    internal MqttResponder(
        IMqttClient client,
        MqttTopicFilter topicFilter,
        Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler,
        IObserver<MqttRespondResult> observer)
    {
        _client = client;
        _aliases = TopicAliasResolver.For(client);
        _topicFilter = topicFilter;
        _handler = handler;
        _observer = observer;
        _stopping = _cancellation.Token;
        client.ApplicationMessageReceivedAsync += OnMessageAsync;
        client.ConnectedAsync += OnConnectedAsync;
        if (client.IsConnected)
        {
            _ = SubscribeAsync();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.ConnectedAsync -= OnConnectedAsync;
        _client.ApplicationMessageReceivedAsync -= OnMessageAsync;
        _cancellation.Cancel();
        _cancellation.Dispose();
        _ = MqttTopicSubscriptions.UnsubscribeQuietlyAsync(_client, _topicFilter.Topic);
    }

    /// <summary>Subscribes again after each connection, because the broker may have dropped the session.</summary>
    /// <param name="args">The connection details.</param>
    /// <returns>A completed task. The client finishes its connection only after this event, so it must not wait for
    /// the answer of the broker.</returns>
    private Task OnConnectedAsync(MqttClientConnectedEventArgs args)
    {
        _ = SubscribeAsync();
        return Task.CompletedTask;
    }

    /// <summary>Starts the handler for a request without blocking the delivery of further messages.</summary>
    /// <param name="args">The received message.</param>
    /// <returns>A completed task.</returns>
    private Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        var request = _aliases.Resolve(args).ApplicationMessage;
        if (!string.IsNullOrEmpty(request.ResponseTopic) && TopicMatching.IsMatch(request.Topic, _topicFilter.Topic))
        {
            _ = RespondAsync(request);
        }

        return Task.CompletedTask;
    }

    /// <summary>Handles one request and publishes the response.</summary>
    /// <param name="request">The request message.</param>
    /// <returns>The task that completes when the outcome has been reported.</returns>
    private async Task RespondAsync(MqttApplicationMessage request)
    {
        MqttApplicationMessage? response = null;
        MqttClientPublishResult? publishResult = null;
        Exception? error = null;
        try
        {
            var content = await _handler(request, _stopping).ConfigureAwait(false);
            response = MqttRequestExchange.Address(content, request.ResponseTopic, null, request.CorrelationData);
            publishResult = await _client.PublishAsync(response, _stopping).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            error = exception;
        }

        lock (_gate)
        {
            if (!_stopping.IsCancellationRequested)
            {
                _observer.OnNext(new(request, response, publishResult, error));
            }
        }
    }

    /// <summary>Subscribes to the request topics and reports a refusal.</summary>
    /// <returns>The task that completes when the broker has answered. It never fails.</returns>
    private async Task SubscribeAsync()
    {
        try
        {
            await MqttTopicSubscriptions.SubscribeAsync(
                _client,
                new() { TopicFilters = [_topicFilter] },
                TimeProvider.System,
                _stopping).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // A lost connection is not reported, because the next connection subscribes again.
            var isRefusedOrSilent = exception is not MqttCommunicationException
                or MqttSubscriptionRejectedException
                or MqttCommunicationTimedOutException;
            if (isRefusedOrSilent && _client.IsConnected && !_stopping.IsCancellationRequested)
            {
                lock (_gate)
                {
                    _observer.OnError(exception);
                }
            }
        }
    }
}
