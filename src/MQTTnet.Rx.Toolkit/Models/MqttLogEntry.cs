// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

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
}
