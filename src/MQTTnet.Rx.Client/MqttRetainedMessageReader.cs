// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Collects the retained messages of one topic filter.</summary>
internal sealed class MqttRetainedMessageReader : IAsyncDisposable
{
    /// <summary>The MQTT client.</summary>
    private readonly IMqttClient _client;

    /// <summary>Restores the topics of messages that carry only an alias.</summary>
    private readonly TopicAliasResolver _aliases;

    /// <summary>The topic filter.</summary>
    private readonly string _topicFilter;

    /// <summary>The time without a further message after which the collection is complete.</summary>
    private readonly TimeSpan _quietPeriod;

    /// <summary>Measures the quiet period.</summary>
    private readonly ITimer _timer;

    /// <summary>Guards the messages and the start of the quiet period.</summary>
    private readonly Lock _gate = new();

    /// <summary>The messages in the order of their arrival.</summary>
    private readonly List<MqttApplicationMessage> _messages = [];

    /// <summary>Completes after the quiet period without a value, or with an error when the connection is lost.</summary>
    private readonly TaskCompletionSource<MqttCommunicationException?> _complete = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Whether the broker has confirmed the subscription.</summary>
    private bool _isSubscribed;

    /// <summary>Initializes a new instance of the <see cref="MqttRetainedMessageReader"/> class.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="topicFilter">The topic filter.</param>
    /// <param name="quietPeriod">The time without a further message after which the collection is complete.</param>
    /// <param name="timeProvider">The clock.</param>
    private MqttRetainedMessageReader(
        IMqttClient client,
        string topicFilter,
        in TimeSpan quietPeriod,
        TimeProvider timeProvider)
    {
        _client = client;
        _aliases = TopicAliasResolver.For(client);
        _topicFilter = topicFilter;
        _quietPeriod = quietPeriod;
        _timer = timeProvider.CreateTimer(
            _ => _complete.TrySetResult(null),
            null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
        client.ApplicationMessageReceivedAsync += OnMessageAsync;
        client.DisconnectedAsync += OnDisconnectedAsync;
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _client.DisconnectedAsync -= OnDisconnectedAsync;
        _client.ApplicationMessageReceivedAsync -= OnMessageAsync;
        _ = MqttTopicSubscriptions.UnsubscribeQuietlyAsync(_client, _topicFilter);
        return _timer.DisposeAsync();
    }

    /// <summary>Collects the retained messages of a topic filter.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="topicFilter">The topic filter.</param>
    /// <param name="quietPeriod">The time without a further message after which the collection is complete.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>The retained messages in the order of their arrival.</returns>
    /// <exception cref="MqttCommunicationException">
    /// The broker refused the subscription or the connection was lost.
    /// </exception>
    internal static async Task<IReadOnlyList<MqttApplicationMessage>> ReadAsync(
        IMqttClient client,
        string topicFilter,
        TimeSpan quietPeriod,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        await using var reader = new MqttRetainedMessageReader(client, topicFilter, quietPeriod, timeProvider);
        await MqttTopicSubscriptions.SubscribeAsync(
            client,
            new() { TopicFilters = [new() { Topic = topicFilter, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce }] },
            timeProvider,
            cancellationToken).ConfigureAwait(false);
        reader.StartQuietPeriod();
        var error = await reader._complete.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        return error is null ? reader.GetMessages() : throw error;
    }

    /// <summary>Starts to wait for the end of the messages, because the first ones can arrive before the confirmation.</summary>
    private void StartQuietPeriod()
    {
        lock (_gate)
        {
            _isSubscribed = true;
            _ = _timer.Change(_quietPeriod, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Copies the collected messages.</summary>
    /// <returns>The messages.</returns>
    private IReadOnlyList<MqttApplicationMessage> GetMessages()
    {
        lock (_gate)
        {
            return [.. _messages];
        }
    }

    /// <summary>Collects a retained message and restarts the quiet period.</summary>
    /// <param name="args">The received message.</param>
    /// <returns>A completed task.</returns>
    private Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        var message = _aliases.Resolve(args).ApplicationMessage;
        if (message.Retain && TopicMatching.IsMatch(message.Topic, _topicFilter))
        {
            lock (_gate)
            {
                _messages.Add(message);
                if (_isSubscribed)
                {
                    _ = _timer.Change(_quietPeriod, Timeout.InfiniteTimeSpan);
                }
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>Fails the collection, because the remaining messages do not arrive.</summary>
    /// <param name="args">The disconnect details.</param>
    /// <returns>A completed task.</returns>
    private Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs args)
    {
        _ = _complete.TrySetResult(
            new("The connection was lost before all retained messages arrived.", args.Exception));
        return Task.CompletedTask;
    }
}
