// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Describes one Toolkit log entry.</summary>
/// <param name="Timestamp">The local time when the entry was created.</param>
/// <param name="Level">The importance of the entry.</param>
/// <param name="Source">The component that created the entry.</param>
/// <param name="Message">The entry text.</param>
internal sealed record MqttLogEntry(
    DateTimeOffset Timestamp,
    ToolkitLogLevel Level,
    string Source,
    string Message)
{
    /// <summary>Gets the exception text, including the stack trace, when the entry reports a failure.</summary>
    public string? Detail { get; init; }

    /// <summary>Gets a value indicating whether the entry reports an error.</summary>
    public bool IsError => Level == ToolkitLogLevel.Error;

    /// <summary>Determines whether the source, the message or the exception text contains a text.</summary>
    /// <param name="text">The text to find in any letter case.</param>
    /// <returns><see langword="true"/> when a value contains the text.</returns>
    internal bool Contains(string text) =>
        Source.Contains(text, StringComparison.OrdinalIgnoreCase)
        || Message.Contains(text, StringComparison.OrdinalIgnoreCase)
        || (Detail is not null && Detail.Contains(text, StringComparison.OrdinalIgnoreCase));

    /// <summary>Writes the complete entry as text.</summary>
    /// <returns>The values on separate lines.</returns>
    internal string Describe()
    {
        var text = string.Create(CultureInfo.InvariantCulture, $"{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz}  {Level}  {Source}{Environment.NewLine}{Message}");
        return Detail is null ? text : $"{text}{Environment.NewLine}{Environment.NewLine}{Detail}";
    }
}
