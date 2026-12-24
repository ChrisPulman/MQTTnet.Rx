// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Finds out whether the client itself rejects a packet.</summary>
/// <remarks>The client reports an invalid packet of the server with the same exception as an own packet that it cannot
/// send. Only the second failure repeats with every attempt.</remarks>
internal static class OutboundPacketCheck
{
    /// <summary>The initial size and the growth of the encoding buffer in bytes.</summary>
    private const int BufferSize = 256;

    /// <summary>Determines whether a message can be sent.</summary>
    /// <param name="message">The message.</param>
    /// <param name="maximumPacketSize">The largest packet that the server accepts, or 0 when it has no limit.</param>
    /// <returns><see langword="true"/> when the client and the limit accept the message.</returns>
    internal static bool IsSendable(MqttApplicationMessage message, uint maximumPacketSize)
    {
        try
        {
            MqttTopicValidator.ThrowIfInvalid(message);
            var packetSize = MqttServerCapabilities.MeasurePacket(message);
            return maximumPacketSize == 0 || packetSize <= maximumPacketSize;
        }
        catch (MqttProtocolViolationException)
        {
            return false;
        }
    }

    /// <summary>Determines whether subscription changes can be sent in one packet.</summary>
    /// <param name="changes">The changes, which are either all subscriptions or all unsubscriptions.</param>
    /// <returns><see langword="true"/> when the client accepts the packet.</returns>
    internal static bool IsSendable(List<SubscriptionChange> changes)
    {
        var first = changes[0];
        MqttPacket packet = first.Filter is null
            ? new MqttUnsubscribePacket { PacketIdentifier = 1, TopicFilters = changes.ConvertAll(static change => change.Topic), UserProperties = first.UserProperties }
            : new MqttSubscribePacket
            {
                PacketIdentifier = 1,
                SubscriptionIdentifier = first.SubscriptionIdentifier,
                TopicFilters = changes.ConvertAll(static change => change.Filter!),
                UserProperties = first.UserProperties,
            };
        try
        {
            foreach (var change in changes)
            {
                MqttTopicValidator.ThrowIfInvalidSubscribe(change.Topic);
            }

            _ = new MqttPacketFormatterAdapter(MqttProtocolVersion.V500, new(BufferSize, BufferSize)).Encode(packet);
            return true;
        }
        catch (MqttProtocolViolationException)
        {
            return false;
        }
    }
}
