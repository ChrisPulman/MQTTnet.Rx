// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using MQTTnet.Formatter;
using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Creates messages to publish from observed messages.</summary>
internal static class CapturedMessageConverter
{
    /// <summary>
    /// Creates a message with the same content. Topic aliases and subscription identifiers belong to the original connection and are left
    /// out. Metadata is left out for connections before MQTT 5, which cannot send it.
    /// </summary>
    /// <param name="message">The observed message.</param>
    /// <param name="options">The replay options.</param>
    /// <returns>The message to publish.</returns>
    internal static MqttApplicationMessage Convert(ReceivedMqttMessage message, ReplayOptions options)
    {
        var result = new MqttApplicationMessage
        {
            Topic = options.TopicPrefix + message.Topic,
            Payload = new(message.RawPayload),
            QualityOfServiceLevel = message.QualityOfService,
            Retain = options.KeepsRetain && message.Retain,
        };
        if (options.ProtocolVersion != MqttProtocolVersion.V500)
        {
            return result;
        }

        result.ContentType = message.ContentType;
        result.PayloadFormatIndicator = message.PayloadFormatIndicator;
        result.ResponseTopic = message.ResponseTopic;
        result.CorrelationData = message.CorrelationData;
        result.MessageExpiryInterval = message.MessageExpiryInterval;
        result.UserProperties = [with(message.UserProperties.Count)];
        foreach (var property in message.UserProperties)
        {
            result.UserProperties.Add(new(property.Name, Encoding.UTF8.GetBytes(property.Value)));
        }

        return result;
    }
}
