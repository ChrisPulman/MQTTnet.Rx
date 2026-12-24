// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Writes messages as JSON Lines, one JSON object per line. <see cref="CaptureReader"/> reads the same format.</summary>
internal static class CaptureWriter
{
    /// <summary>The options that keep the text of other languages readable.</summary>
    private static readonly JsonWriterOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Gets the line end.</summary>
    private static ReadOnlySpan<byte> LineEnd => "\n"u8;

    /// <summary>Writes the messages. Values of user properties whose names announce a secret are masked.</summary>
    /// <param name="destination">Receives the file content.</param>
    /// <param name="messages">The messages in the order of their arrival.</param>
    /// <param name="cancellationToken">Cancels the export.</param>
    /// <returns>A task that completes when everything is written.</returns>
    internal static async Task WriteAsync(Stream destination, IReadOnlyList<StoredMessage> messages, CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>();
        foreach (var message in messages)
        {
            buffer.ResetWrittenCount();
            WriteLine(buffer, message);
            await destination.WriteAsync(buffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Writes one message.</summary>
    /// <param name="buffer">Receives the line.</param>
    /// <param name="message">The message.</param>
    private static void WriteLine(ArrayBufferWriter<byte> buffer, StoredMessage message)
    {
        var content = message.Message;
        using (var writer = new Utf8JsonWriter(buffer, Readable))
        {
            writer.WriteStartObject();
            writer.WriteString(CaptureFields.Time, content.Timestamp);
            writer.WriteString(CaptureFields.Origin, message.Origin == MessageOrigin.Broker ? "broker" : "client");
            WriteOptional(writer, CaptureFields.Client, message.Client);
            writer.WriteString(CaptureFields.Topic, content.Topic);
            writer.WriteNumber(CaptureFields.QualityOfService, message.QualityOfService);
            writer.WriteBoolean(CaptureFields.Retain, content.Retain);
            if (content.Dup)
            {
                writer.WriteBoolean(CaptureFields.Duplicate, true);
            }

            if (content.DetectedFormat == PayloadFormat.Hex)
            {
                writer.WriteBase64String(CaptureFields.BinaryPayload, content.RawPayload);
            }
            else
            {
                writer.WriteString(CaptureFields.Payload, content.RawPayload);
            }

            WriteMetadata(writer, content);
            writer.WriteEndObject();
        }

        buffer.Write(LineEnd);
    }

    /// <summary>Writes the MQTT 5 properties that the message contains.</summary>
    /// <param name="writer">The writer of the line.</param>
    /// <param name="message">The message.</param>
    private static void WriteMetadata(Utf8JsonWriter writer, ReceivedMqttMessage message)
    {
        WriteOptional(writer, CaptureFields.ContentType, message.ContentType);
        if (message.PayloadFormatIndicator != MqttPayloadFormatIndicator.Unspecified)
        {
            writer.WriteNumber(CaptureFields.FormatIndicator, (int)message.PayloadFormatIndicator);
        }

        WriteOptional(writer, CaptureFields.ResponseTopic, message.ResponseTopic);
        if (message.CorrelationData is { Length: > 0 } correlation)
        {
            writer.WriteBase64String(CaptureFields.CorrelationData, correlation);
        }

        if (message.MessageExpiryInterval != 0)
        {
            writer.WriteNumber(CaptureFields.ExpiryInterval, message.MessageExpiryInterval);
        }

        if (message.UserProperties.Count == 0)
        {
            return;
        }

        writer.WriteStartArray(CaptureFields.UserProperties);
        foreach (var property in message.UserProperties)
        {
            writer.WriteStartObject();
            writer.WriteString(CaptureFields.Name, property.Name);
            writer.WriteString(CaptureFields.Value, SecretMask.GetValue(property));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    /// <summary>Writes a text unless it is missing.</summary>
    /// <param name="writer">The writer of the line.</param>
    /// <param name="name">The field name.</param>
    /// <param name="value">The value.</param>
    private static void WriteOptional(Utf8JsonWriter writer, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            writer.WriteString(name, value);
        }
    }
}
