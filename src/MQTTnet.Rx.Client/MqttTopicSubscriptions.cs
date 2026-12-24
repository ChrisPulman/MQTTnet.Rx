// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Subscribes MQTT clients on behalf of operators that own their subscription.</summary>
internal static class MqttTopicSubscriptions
{
    /// <summary>The time limit for clients without options, which matches the MQTTnet default.</summary>
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(100);

    /// <summary>Subscribes within the timeout of the client options.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="options">The requested topic filters.</param>
    /// <param name="timeProvider">Measures the timeout.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>The task that completes when the broker has accepted the subscription.</returns>
    /// <exception cref="MqttCommunicationTimedOutException">The broker did not answer within the timeout.</exception>
    /// <exception cref="MqttSubscriptionRejectedException">The broker refused the subscription.</exception>
    internal static async Task SubscribeAsync(
        IMqttClient client,
        MqttClientSubscribeOptions options,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        // MQTTnet applies its own time limit only to requests without a cancellable token.
        using var timeout = new CancellationTokenSource(TimerLimits.Limit(client.Options?.Timeout ?? DefaultTimeout), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        try
        {
            await SubscribeAsync(client, options, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            throw new MqttCommunicationTimedOutException(exception);
        }
    }

    /// <summary>Subscribes without a time limit.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="options">The requested topic filters.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>The task that completes when the broker has accepted the subscription.</returns>
    /// <exception cref="MqttSubscriptionRejectedException">The broker refused the subscription.</exception>
    internal static async Task SubscribeAsync(
        IMqttClient client,
        MqttClientSubscribeOptions options,
        CancellationToken cancellationToken)
    {
        var result = await client.SubscribeAsync(options, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            throw new MqttSubscriptionRejectedException(result);
        }
    }

    /// <summary>Unsubscribes from a topic filter and ignores failures.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="topicFilter">The topic filter.</param>
    /// <returns>The task that completes when the broker has answered or the operation has failed.</returns>
    internal static async Task UnsubscribeQuietlyAsync(IMqttClient client, string topicFilter)
    {
        try
        {
            var options = new MqttClientUnsubscribeOptionsBuilder().WithTopicFilter(topicFilter).Build();
            _ = await client.UnsubscribeAsync(options, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // The caller already has its result, and a client that is offline has no subscription to remove.
            System.Diagnostics.Trace.TraceInformation("MQTT unsubscribe from '{0}' failed: {1}", topicFilter, exception.Message);
        }
    }
}
