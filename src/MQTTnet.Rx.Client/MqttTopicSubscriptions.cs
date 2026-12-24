// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Subscribes MQTT clients on behalf of operators that own their subscription.</summary>
internal static class MqttTopicSubscriptions
{
    /// <summary>Subscribes to a topic filter.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="topicFilter">The topic filter.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>The task that completes when the broker has accepted the subscription.</returns>
    /// <exception cref="MqttSubscriptionRejectedException">The broker refused the subscription.</exception>
    internal static async Task SubscribeAsync(
        IMqttClient client,
        MqttTopicFilter topicFilter,
        CancellationToken cancellationToken)
    {
        var options = new MqttClientSubscribeOptionsBuilder().WithTopicFilter(topicFilter).Build();
        var result = await client.SubscribeAsync(options, cancellationToken).ConfigureAwait(false);
        foreach (var item in result.Items)
        {
            if (item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2)
            {
                throw new MqttSubscriptionRejectedException(result);
            }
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
