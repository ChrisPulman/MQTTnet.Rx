// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Converts log entries into the rows of an exported table.</summary>
internal static class LogTable
{
    /// <summary>The column names.</summary>
    private static readonly string[] Columns = ["Time", "Level", "Source", "Message", "Details"];

    /// <summary>Creates the table.</summary>
    /// <param name="entries">The entries in the order of the table.</param>
    /// <returns>The column names, followed by one row per entry.</returns>
    internal static IEnumerable<string?[]> Create(IEnumerable<MqttLogEntry> entries)
    {
        yield return Columns;
        foreach (var entry in entries)
        {
            yield return [entry.Timestamp.ToString("O", CultureInfo.InvariantCulture), entry.Level.ToString(), entry.Source, entry.Message, entry.Detail];
        }
    }
}
