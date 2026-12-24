// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Diagnostics;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Writes messages as a table for spreadsheets.</summary>
internal static class CsvExport
{
    /// <summary>The column names.</summary>
    internal const string Header = "Time,Seen by,Client,Topic,QoS,Retain,Duplicate,Bytes,Format,Content type,Response topic,Correlation data,User properties,Payload";

    /// <summary>The characters that make a spreadsheet read a cell as a formula, including the full-width forms used in East Asia.</summary>
    private const string FormulaStarts = "=+-@\t\r\n＝＋－＠";

    /// <summary>The line end defined for CSV files.</summary>
    private const string LineEnd = "\r\n";

    /// <summary>The characters that need a quoted cell. Some countries separate the cells with semicolons.</summary>
    private static readonly SearchValues<char> QuotedCharacters = SearchValues.Create(",;\"\r\n\t");

    /// <summary>Writes the messages. The byte order mark tells spreadsheets that the file contains UTF-8.</summary>
    /// <param name="destination">Receives the file content.</param>
    /// <param name="messages">The messages.</param>
    /// <param name="cancellationToken">Cancels the export.</param>
    /// <returns>A task that completes when everything is written.</returns>
    internal static async Task WriteAsync(Stream destination, IReadOnlyList<StoredMessage> messages, CancellationToken cancellationToken)
    {
        await destination.WriteAsync(Encoding.UTF8.Preamble.ToArray(), cancellationToken).ConfigureAwait(false);
        await WriteLineAsync(destination, Header, cancellationToken).ConfigureAwait(false);
        foreach (var message in messages)
        {
            await WriteLineAsync(destination, FormatRow(message), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Writes a value so that a spreadsheet shows it as text and never runs it as a formula. Numbers stay numbers.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The cell.</returns>
    internal static string FormatCell(string value)
    {
        var text = value.Length > 0 && FormulaStarts.Contains(value[0], StringComparison.Ordinal) && !IsPlainNumber(value) ? $"'{value}" : value;
        return text.AsSpan().ContainsAny(QuotedCharacters) ? $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : text;
    }

    /// <summary>Creates the line of a message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The line.</returns>
    private static string FormatRow(StoredMessage message)
    {
        var content = message.Message;
        return string.Join(
            ',',
            content.Timestamp.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", CultureInfo.InvariantCulture),
            $"{message.Origin}",
            FormatCell(message.Client),
            FormatCell(content.Topic),
            $"{message.QualityOfService}",
            content.Retain ? "true" : "false",
            content.Dup ? "true" : "false",
            content.PayloadBytes.ToString(CultureInfo.InvariantCulture),
            $"{content.DetectedFormat}",
            FormatCell(content.ContentType ?? string.Empty),
            FormatCell(content.ResponseTopic ?? string.Empty),
            content.CorrelationDataHex,
            FormatCell(FormatUserProperties(content.UserProperties)),
            FormatCell(content.Payload));
    }

    /// <summary>Joins the user properties without their secrets.</summary>
    /// <param name="properties">The user properties.</param>
    /// <returns>The text.</returns>
    private static string FormatUserProperties(IReadOnlyList<MqttUserPropertyValue> properties)
    {
        var values = new string[properties.Count];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = $"{properties[index].Name}={SecretMask.GetValue(properties[index])}";
        }

        return string.Join("; ", values);
    }

    /// <summary>Determines whether a value consists only of a number.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> for text such as <c>-12.5</c>.</returns>
    private static bool IsPlainNumber(string value) =>
        double.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var number)
        && double.IsFinite(number);

    /// <summary>Writes a line.</summary>
    /// <param name="destination">Receives the line.</param>
    /// <param name="line">The line.</param>
    /// <param name="cancellationToken">Cancels the export.</param>
    /// <returns>A task that completes when the line is written.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ValueTask WriteLineAsync(Stream destination, string line, CancellationToken cancellationToken) =>
        destination.WriteAsync(Encoding.UTF8.GetBytes(line + LineEnd), cancellationToken);
}
