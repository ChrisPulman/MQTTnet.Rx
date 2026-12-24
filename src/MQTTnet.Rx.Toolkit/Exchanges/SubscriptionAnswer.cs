// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Compares the answer to a subscription request with the request.</summary>
internal static class SubscriptionAnswer
{
    /// <summary>Adds the topic filters that the broker refused or accepted with a lower quality of service.</summary>
    /// <param name="exchange">The exchange, which starts with the request.</param>
    /// <param name="answer">The answer.</param>
    internal static void Check(PacketExchange exchange, MqttPacket? answer)
    {
        if (exchange.First.Packet is not MqttSubscribePacket request || answer is not MqttSubAckPacket subAck)
        {
            return;
        }

        var count = Math.Min(request.TopicFilters.Count, subAck.ReasonCodes.Count);
        for (var index = 0; index < count; index++)
        {
            var filter = request.TopicFilters[index];
            var granted = (int)subAck.ReasonCodes[index];
            var requested = (int)filter.QualityOfServiceLevel;
            if (granted >= Packets.PacketReasons.FirstFailure)
            {
                _ = exchange.AddFinding(ExchangeFindings.Refused, $"{filter.Topic}: refused with {subAck.ReasonCodes[index]}.");
            }
            else if (granted < requested)
            {
                _ = exchange.AddFinding(ExchangeFindings.Downgraded, $"{filter.Topic}: QoS {requested} was requested, but the broker grants only QoS {granted}.");
            }
        }
    }
}
