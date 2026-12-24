// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Reads the JSON Lines files written by <see cref="CaptureWriter"/>.</summary>
internal static class CaptureReader
{
    /// <summary>The largest file that can be opened.</summary>
    internal const long MaximumFileBytes = 512L * 1024 * 1024;

    /// <summary>The source stored in messages from a capture.</summary>
    private const string Source = "Capture";

    /// <summary>Reads a capture. A line that cannot be read is skipped and counted.</summary>
    /// <param name="name">The file name.</param>
    /// <param name="source">The file content.</param>
    /// <param name="maximumMessages">The largest number of messages to read.</param>
    /// <param name="maximumBytes">The approximate memory that the messages may use.</param>
    /// <param name="cancellationToken">Cancels the import.</param>
    /// <returns>The messages in the order of their time.</returns>
    /// <exception cref="InvalidDataException">The file is too large.</exception>
    internal static async Task<MessageCapture> ReadAsync(
        string name,
        Stream source,
        int maximumMessages,
        long maximumBytes,
        CancellationToken cancellationToken)
    {
        if (source.CanSeek && source.Length > MaximumFileBytes)
        {
            throw new InvalidDataException($"{name} is larger than {MaximumFileBytes >> 20} MB.");
        }

        List<StoredMessage> messages = [];
        long skipped = 0;
        long bytes = 0;
        long lineNumber = 0;
        var firstProblem = string.Empty;
        using var reader = new StreamReader(source, Encoding.UTF8);
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (messages.Count >= maximumMessages || bytes > maximumBytes)
            {
                return new(name, Sort(messages), skipped, firstProblem, false);
            }

            try
            {
                var message = new StoredMessage(lineNumber, ReadLine(line));
                messages.Add(message);
                bytes += message.EstimatedBytes;
            }
            catch (Exception exception) when (exception is JsonException or FormatException or InvalidOperationException)
            {
                firstProblem = skipped == 0 ? $"Line {lineNumber}: {exception.Message}" : firstProblem;
                skipped++;
            }
        }

        return new(name, Sort(messages), skipped, firstProblem, true);
    }

    /// <summary>Reads one message.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The message.</returns>
    /// <exception cref="FormatException">A required field is missing or has an invalid value.</exception>
    private static ObservedMessage ReadLine(string line)
    {
        using var document = JsonDocument.Parse(line);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(CaptureFields.Time, out var time))
        {
            throw new FormatException($"The line has no {CaptureFields.Time} field.");
        }

        var topic = ReadText(root, CaptureFields.Topic) ?? throw new FormatException($"The line has no {CaptureFields.Topic} field.");
        var qualityOfService = ReadNumber(root, CaptureFields.QualityOfService);
        if (qualityOfService > (uint)MqttQualityOfServiceLevel.ExactlyOnce)
        {
            throw new FormatException($"{qualityOfService} is not a valid quality of service.");
        }

        var message = new MqttApplicationMessage
        {
            Topic = topic,
            QualityOfServiceLevel = (MqttQualityOfServiceLevel)qualityOfService,
            Retain = ReadFlag(root, CaptureFields.Retain),
            Dup = ReadFlag(root, CaptureFields.Duplicate),
            Payload = new(ReadBytes(root, CaptureFields.BinaryPayload) ?? Encoding.UTF8.GetBytes(ReadText(root, CaptureFields.Payload) ?? string.Empty)),
            ContentType = ReadText(root, CaptureFields.ContentType),
            PayloadFormatIndicator = ReadNumber(root, CaptureFields.FormatIndicator) == 0
                ? MqttPayloadFormatIndicator.Unspecified
                : MqttPayloadFormatIndicator.CharacterData,
            ResponseTopic = ReadText(root, CaptureFields.ResponseTopic),
            CorrelationData = ReadBytes(root, CaptureFields.CorrelationData),
            MessageExpiryInterval = ReadNumber(root, CaptureFields.ExpiryInterval),
            UserProperties = ReadUserProperties(root),
        };
        return new(
            message.ToReceivedMqttMessage(Source, TimeProvider.System) with { Timestamp = time.GetDateTimeOffset() },
            string.Equals(ReadText(root, CaptureFields.Origin), nameof(MessageOrigin.Broker), StringComparison.OrdinalIgnoreCase)
                ? MessageOrigin.Broker
                : MessageOrigin.Client,
            ReadText(root, CaptureFields.Client),
            null);
    }

    /// <summary>Reads a base64 field.</summary>
    /// <param name="root">The line.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The bytes, or null when the field is missing.</returns>
    private static byte[]? ReadBytes(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) ? value.GetBytesFromBase64() : null;

    /// <summary>Reads a Boolean field.</summary>
    /// <param name="root">The line.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value, or <see langword="false"/> when the field is missing.</returns>
    private static bool ReadFlag(JsonElement root, string name) => root.TryGetProperty(name, out var value) && value.GetBoolean();

    /// <summary>Reads a number field.</summary>
    /// <param name="root">The line.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value, or zero when the field is missing.</returns>
    private static uint ReadNumber(JsonElement root, string name) => root.TryGetProperty(name, out var value) ? value.GetUInt32() : 0;

    /// <summary>Reads a text field.</summary>
    /// <param name="root">The line.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value, or null when the field is missing.</returns>
    private static string? ReadText(JsonElement root, string name) => root.TryGetProperty(name, out var value) ? value.GetString() : null;

    /// <summary>Reads the user properties.</summary>
    /// <param name="root">The line.</param>
    /// <returns>The user properties.</returns>
    private static List<MqttUserProperty> ReadUserProperties(JsonElement root)
    {
        List<MqttUserProperty> properties = [];
        if (!root.TryGetProperty(CaptureFields.UserProperties, out var values))
        {
            return properties;
        }

        foreach (var value in values.EnumerateArray())
        {
            properties.Add(new(
                ReadText(value, CaptureFields.Name) ?? string.Empty,
                Encoding.UTF8.GetBytes(ReadText(value, CaptureFields.Value) ?? string.Empty)));
        }

        return properties;
    }

    /// <summary>Orders the messages by time. Messages of the same time keep the order of the file.</summary>
    /// <param name="messages">The messages.</param>
    /// <returns>The ordered messages.</returns>
    private static List<StoredMessage> Sort(List<StoredMessage> messages)
    {
        messages.Sort(static (x, y) =>
        {
            var order = x.Message.Timestamp.CompareTo(y.Message.Timestamp);
            return order == 0 ? x.Number.CompareTo(y.Number) : order;
        });
        return messages;
    }
}
