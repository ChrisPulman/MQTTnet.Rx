// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.Reactive;
#else
namespace MQTTnet.Rx.Extensions;
#endif

/// <summary>Owns one broker subscription and receives its messages.</summary>
internal sealed class MqttMessageSubscription : IDisposable, IAsyncDisposable
{
    /// <summary>The subscribed client.</summary>
    private readonly IMqttClient _client;

    /// <summary>Receives the messages.</summary>
    private readonly Func<MqttApplicationMessage, ValueTask> _receive;

    /// <summary>The subscribed topic filter.</summary>
    private readonly string _topicFilter;

    /// <summary>Tracks disposal.</summary>
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="MqttMessageSubscription"/> class.</summary>
    /// <param name="client">The subscribed client.</param>
    /// <param name="topicFilter">The subscribed topic filter.</param>
    /// <param name="receive">Receives the messages.</param>
    private MqttMessageSubscription(
        IMqttClient client,
        string topicFilter,
        Func<MqttApplicationMessage, ValueTask> receive)
    {
        _client = client;
        _topicFilter = topicFilter;
        _receive = receive;
        client.ApplicationMessageReceivedAsync += OnReceivedAsync;
    }

    /// <summary>Stops receiving and unsubscribes in the background.</summary>
    public void Dispose() => _ = DisposeAsync().AsTask();

    /// <summary>Stops receiving and unsubscribes.</summary>
    /// <returns>A value task that represents the asynchronous operation.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _client.ApplicationMessageReceivedAsync -= OnReceivedAsync;
        try
        {
            var options = new MqttClientUnsubscribeOptionsBuilder().WithTopicFilter(_topicFilter).Build();
            _ = await _client.UnsubscribeAsync(options, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // The connection ended, so the broker can no longer be told.
            System.Diagnostics.Debug.WriteLine(exception);
        }
    }

    /// <summary>Subscribes and waits until the broker accepts the subscription.</summary>
    /// <param name="client">The connected client.</param>
    /// <param name="topicFilter">The topic filter to subscribe to.</param>
    /// <param name="receive">Receives the matching messages. The client waits for it before it reads the next message.</param>
    /// <param name="cancellationToken">Cancels subscribing.</param>
    /// <returns>The active subscription.</returns>
    /// <exception cref="MqttCommunicationException">The broker refused the subscription.</exception>
    internal static async Task<MqttMessageSubscription> StartAsync(
        IMqttClient client,
        MqttTopicFilter topicFilter,
        Func<MqttApplicationMessage, ValueTask> receive,
        CancellationToken cancellationToken)
    {
        var subscription = new MqttMessageSubscription(client, topicFilter.Topic, receive);
        try
        {
            var options = new MqttClientSubscribeOptionsBuilder().WithTopicFilter(topicFilter).Build();
            var result = await client.SubscribeAsync(options, cancellationToken).ConfigureAwait(false);
            foreach (var item in result.Items)
            {
                if (item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2)
                {
                    throw new MqttCommunicationException(
                        $"The broker refused the subscription to '{topicFilter.Topic}': {item.ResultCode}.");
                }
            }

            return subscription;
        }
        catch
        {
            await subscription.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Forwards a message that matches the topic filter.</summary>
    /// <param name="eventArgs">Holds the received message.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private Task OnReceivedAsync(MqttApplicationMessageReceivedEventArgs eventArgs)
    {
        var message = eventArgs.ApplicationMessage;
        return MqttTopicFilterComparer.Compare(message.Topic, _topicFilter) == MqttTopicFilterCompareResult.IsMatch
            ? _receive(message).AsTask()
            : Task.CompletedTask;
    }
}
