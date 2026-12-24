// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Applies the MQTT 5 message expiry interval to the time that a message spent in the queue.</summary>
internal static class QueuedMessageExpiry
{
    /// <summary>Gets the message to send now.</summary>
    /// <param name="message">The queued message.</param>
    /// <param name="utcNow">The current time.</param>
    /// <returns>The message with its remaining expiry interval, or <see langword="null"/> when it expired.</returns>
    internal static MqttApplicationMessage? GetUnexpiredMessage(ResilientMqttApplicationMessage message, in DateTimeOffset utcNow)
    {
        var applicationMessage = message.ApplicationMessage!;
        if (applicationMessage is not { MessageExpiryInterval: > 0 } || message.EnqueuedAt is not { } enqueuedAt)
        {
            return applicationMessage;
        }

        var queuedSeconds = (long)(utcNow - enqueuedAt).TotalSeconds;
        if (queuedSeconds <= 0)
        {
            return applicationMessage;
        }

        return queuedSeconds < applicationMessage.MessageExpiryInterval
            ? CopyWithExpiry(applicationMessage, (uint)(applicationMessage.MessageExpiryInterval - queuedSeconds))
            : null;
    }

    /// <summary>Copies a message with another expiry interval.</summary>
    /// <param name="message">The message.</param>
    /// <param name="messageExpiryInterval">The expiry interval in seconds.</param>
    /// <returns>The copy.</returns>
    private static MqttApplicationMessage CopyWithExpiry(MqttApplicationMessage message, uint messageExpiryInterval) => new()
    {
        ContentType = message.ContentType,
        CorrelationData = message.CorrelationData,
        Dup = message.Dup,
        MessageExpiryInterval = messageExpiryInterval,
        Payload = message.Payload,
        PayloadFormatIndicator = message.PayloadFormatIndicator,
        QualityOfServiceLevel = message.QualityOfServiceLevel,
        ResponseTopic = message.ResponseTopic,
        Retain = message.Retain,
        SubscriptionIdentifiers = message.SubscriptionIdentifiers,
        Topic = message.Topic,
        TopicAlias = message.TopicAlias,
        UserProperties = message.UserProperties,
    };
}
