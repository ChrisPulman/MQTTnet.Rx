// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Converts exchanges into the rows of an exported table.</summary>
internal static class ExchangeTable
{
    /// <summary>The column names.</summary>
    private static readonly string[] Columns =
        ["Time", "Source", "Client", "Exchange", "Direction", "Packet ID", "Topic", "State", "Duration (ms)", "Findings", "Explanation", "Packets"];

    /// <summary>Creates the table.</summary>
    /// <param name="rows">The exchanges in the order of the table.</param>
    /// <returns>The column names, followed by one row per exchange.</returns>
    internal static IEnumerable<string?[]> Create(IEnumerable<ExchangeRow> rows)
    {
        yield return Columns;
        foreach (var row in rows)
        {
            List<string> steps = [];
            foreach (var step in row.Steps)
            {
                steps.Add($"{step.Text} ({step.Time.TrimStart('+')})");
            }

            yield return
            [
                row.First.Timestamp.ToString("O", CultureInfo.InvariantCulture),
                row.First.Source,
                row.First.ClientId,
                row.Name,
                row.DirectionText,
                row.Identifier,
                row.First.Topic,
                row.StateText,
                row.Duration.TotalMilliseconds.ToString("0.###", CultureInfo.InvariantCulture),
                row.FindingsText,
                row.Explanation.ReplaceLineEndings(" "),
                string.Join("; ", steps),
            ];
        }
    }
}
