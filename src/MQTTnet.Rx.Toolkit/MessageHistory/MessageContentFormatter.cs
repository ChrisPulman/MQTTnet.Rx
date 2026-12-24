// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Creates the text of the message views.</summary>
internal static class MessageContentFormatter
{
    /// <summary>The largest number of characters or payload bytes shown at once. More would block the window.</summary>
    internal const int MaximumLength = 65_536;

    /// <summary>The number of bytes in one line of the hexadecimal view.</summary>
    private const int BytesPerLine = 16;

    /// <summary>The offset of the first control character after the printable ASCII characters.</summary>
    private const byte Delete = 0x7F;

    /// <summary>The options for readable JSON.</summary>
    private static readonly JsonWriterOptions Readable = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Creates a view of a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="view">The requested view.</param>
    /// <returns>The content of the view.</returns>
    internal static MessageContent Format(StoredMessage message, MessageView view) => view switch
    {
        MessageView.Properties => new(MessageProperties.Describe(message), string.Empty),
        _ when message.Message.RawPayload.Length == 0 => new(string.Empty, "The payload is empty."),
        MessageView.Json => FormatJson(message.Message),
        MessageView.Hex => FormatHex(message.Message.RawPayload),
        MessageView.Base64 => Shorten(message.Message.RawPayloadBase64, string.Empty),
        _ => Shorten(
            message.Message.Payload,
            message.Message.DetectedFormat == PayloadFormat.Hex ? "The payload is not text. Its bytes are shown as hexadecimal digits." : string.Empty),
    };

    /// <summary>Creates the hexadecimal view.</summary>
    /// <param name="payload">The payload.</param>
    /// <returns>The content.</returns>
    private static MessageContent FormatHex(byte[] payload)
    {
        var shown = Math.Min(payload.Length, MaximumLength);
        var text = new StringBuilder();
        for (var offset = 0; offset < shown; offset += BytesPerLine)
        {
            var line = payload.AsSpan(offset, Math.Min(BytesPerLine, shown - offset));
            _ = text.Append(CultureInfo.InvariantCulture, $"{offset:X6}  ");
            for (var index = 0; index < BytesPerLine; index++)
            {
                _ = index < line.Length ? text.Append(CultureInfo.InvariantCulture, $"{line[index]:X2} ") : text.Append("   ");
            }

            _ = text.Append(' ');
            foreach (var value in line)
            {
                _ = text.Append(value is >= (byte)' ' and < Delete ? (char)value : '.');
            }

            _ = text.Append('\n');
        }

        return new(text.ToString(), DescribeLimit(shown, payload.Length, "bytes"));
    }

    /// <summary>Creates the JSON view.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The indented JSON, or the payload text with an explanation when it is not valid.</returns>
    private static MessageContent FormatJson(ReceivedMqttMessage message)
    {
        try
        {
            using var document = JsonDocument.Parse(message.RawPayload);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, Readable))
            {
                document.WriteTo(writer);
            }

            return Shorten(Encoding.UTF8.GetString(stream.GetBuffer().AsSpan(0, (int)stream.Length)), string.Empty);
        }
        catch (JsonException exception)
        {
            return Shorten(message.Payload, $"The payload is not valid JSON: {exception.Message}");
        }
    }

    /// <summary>Limits the length of a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="note">The note of the view.</param>
    /// <returns>The content.</returns>
    private static MessageContent Shorten(string text, string note) => text.Length <= MaximumLength
        ? new(text, note)
        : new(text[..MaximumLength], $"{note} {DescribeLimit(MaximumLength, text.Length, "characters")}".TrimStart());

    /// <summary>Explains that only a part is shown.</summary>
    /// <param name="shown">The length of the shown part.</param>
    /// <param name="total">The complete length.</param>
    /// <param name="unit">The unit of both lengths.</param>
    /// <returns>The explanation, or an empty text when everything is shown.</returns>
    private static string DescribeLimit(int shown, int total, string unit) =>
        shown == total ? string.Empty : $"Only the first {shown:N0} of {total:N0} {unit} are shown. Export the message to get all of it.";
}
