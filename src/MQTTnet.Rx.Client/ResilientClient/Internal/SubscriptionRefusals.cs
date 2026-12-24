// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Finds the filters that a server refused.</summary>
internal static class SubscriptionRefusals
{
    /// <summary>Gets the refused filters of a SUBACK packet.</summary>
    /// <param name="result">The subscribe result.</param>
    /// <returns>The refused filters.</returns>
    internal static List<MqttTopicFilter> GetRefusedFilters(MqttClientSubscribeResult result)
    {
        List<MqttTopicFilter> filters = [];
        foreach (var item in result.Items)
        {
            if (item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2)
            {
                filters.Add(item.TopicFilter);
            }
        }

        return filters;
    }

    /// <summary>Gets the refused topics of an UNSUBACK packet.</summary>
    /// <param name="result">The unsubscribe result.</param>
    /// <returns>The refused topics.</returns>
    internal static List<string> GetRefusedTopics(MqttClientUnsubscribeResult result)
    {
        List<string> topics = [];
        foreach (var item in result.Items)
        {
            if (item.ResultCode >= MqttClientUnsubscribeResultCode.UnspecifiedError)
            {
                topics.Add(item.TopicFilter);
            }
        }

        return topics;
    }
}
