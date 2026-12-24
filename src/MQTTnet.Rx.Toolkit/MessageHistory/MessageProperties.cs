// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Describes the MQTT properties of a message.</summary>
internal static class MessageProperties
{
    /// <summary>The width of the property names.</summary>
    private const int NameWidth = 26;

    /// <summary>Describes every property on a line of its own.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The text.</returns>
    internal static string Describe(StoredMessage message)
    {
        var content = message.Message;
        var text = new StringBuilder();
        Append(text, "Topic", content.Topic);
        Append(text, "Time", content.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture));
        Append(text, "Seen by", message.Origin == MessageOrigin.Broker ? "Embedded broker" : "Toolkit client");
        Append(text, "Publisher", message.Client.Length == 0 ? "Unknown, because MQTT does not forward it" : message.Client);
        Append(text, "Quality of service", $"{message.QualityOfService} ({content.QualityOfService})");
        Append(text, "Retain", content.Retain ? "Yes" : "No");
        Append(text, "Duplicate delivery", content.Dup ? "Yes" : "No");
        Append(text, "Payload", $"{FormatSize(content)}, {content.DetectedFormat}");
        Append(text, "Payload format indicator", content.PayloadFormatIndicator == MqttPayloadFormatIndicator.CharacterData ? "UTF-8 text" : "Not specified");
        AppendOptional(text, "Content type", content.ContentType);
        AppendOptional(text, "Response topic", content.ResponseTopic);
        AppendOptional(text, "Correlation data (hex)", content.CorrelationDataHex);
        AppendOptional(text, "Expires after (s)", content.MessageExpiryInterval == 0 ? string.Empty : $"{content.MessageExpiryInterval}");
        AppendOptional(text, "Subscription identifiers", content.SubscriptionIdentifiersText);
        AppendOptional(text, "Topic alias", content.TopicAlias == 0 ? string.Empty : $"{content.TopicAlias}");
        foreach (var property in content.UserProperties)
        {
            Append(text, $"User property {property.Name}", SecretMask.GetValue(property));
        }

        return text.ToString();
    }

    /// <summary>Describes the most important properties in one line.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The text.</returns>
    internal static string Summarize(StoredMessage message)
    {
        var content = message.Message;
        var text = new StringBuilder();
        _ = text.Append(
            CultureInfo.InvariantCulture,
            $"{content.Timestamp:yyyy-MM-dd HH:mm:ss.fff}  |  QoS {message.QualityOfService}  |  {FormatSize(content)}, {content.DetectedFormat}");
        if (content.Retain)
        {
            _ = text.Append("  |  Retained");
        }

        if (message.Client.Length > 0)
        {
            _ = text.Append("  |  From ").Append(message.Client);
        }

        return text.ToString();
    }

    /// <summary>Adds a property.</summary>
    /// <param name="text">The text to extend.</param>
    /// <param name="name">The property name.</param>
    /// <param name="value">The property value.</param>
    private static void Append(StringBuilder text, string name, string value) =>
        _ = text.Append(name.PadRight(NameWidth)).Append(' ').Append(value).Append('\n');

    /// <summary>Adds a property unless the message does not contain it.</summary>
    /// <param name="text">The text to extend.</param>
    /// <param name="name">The property name.</param>
    /// <param name="value">The property value, or an empty text.</param>
    private static void AppendOptional(StringBuilder text, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            Append(text, name, value);
        }
    }

    /// <summary>Describes the payload size.</summary>
    /// <param name="content">The message.</param>
    /// <returns>The text.</returns>
    private static string FormatSize(ReceivedMqttMessage content) =>
        content.PayloadBytes == 1 ? "1 byte" : string.Create(CultureInfo.InvariantCulture, $"{content.PayloadBytes:N0} bytes");
}
