// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Converts packets into the rows of an exported table.</summary>
internal static class PacketTable
{
    /// <summary>The column names.</summary>
    private static readonly string[] Columns =
    [
        "Time", "Source", "Direction", "Client", "Packet", "Packet ID", "Topic", "QoS", "DUP", "Retain", "Size", "Reason", "Failure", "Details", "Payload",
    ];

    /// <summary>Creates the table.</summary>
    /// <param name="entries">The packets in the order of the table.</param>
    /// <returns>The column names, followed by one row per packet. Credentials are not part of the rows.</returns>
    internal static IEnumerable<string?[]> Create(IEnumerable<PacketEntry> entries)
    {
        yield return Columns;
        foreach (var entry in entries)
        {
            yield return
            [
                entry.Timestamp.ToString("O", CultureInfo.InvariantCulture),
                entry.Source,
                entry.DirectionText,
                entry.ClientId,
                entry.Name,
                entry.PacketIdentifier?.ToString(CultureInfo.InvariantCulture),
                entry.Topic,
                entry.QualityOfService,
                entry.DuplicateText,
                entry.RetainText,
                entry.Length?.ToString(CultureInfo.InvariantCulture),
                entry.ReasonText,
                PacketEntry.FormatFlag(entry.IsFailure),
                FormatDetails(entry),
                PacketDetails.GetPayloadText(entry),
            ];
        }
    }

    /// <summary>Writes the values of a packet into one cell.</summary>
    /// <param name="entry">The packet.</param>
    /// <returns>The values, separated by semicolons.</returns>
    private static string FormatDetails(PacketEntry entry)
    {
        List<string> values = [];
        foreach (var field in PacketDetails.GetFields(entry))
        {
            values.Add($"{field.Name}: {field.Value}");
        }

        return string.Join("; ", values);
    }
}
