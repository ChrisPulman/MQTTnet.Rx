// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Latency;

/// <summary>Converts measurements into the rows of an exported table.</summary>
internal static class LatencyTable
{
    /// <summary>Creates the table.</summary>
    /// <param name="samples">The measurements in the order of the table.</param>
    /// <returns>The column names, followed by one row per measurement.</returns>
    internal static IEnumerable<string?[]> Create(IEnumerable<LatencySample> samples)
    {
        yield return ["Number", "Time", "Duration (ms)", "Result"];
        foreach (var sample in samples)
        {
            yield return
            [
                sample.Number.ToString(CultureInfo.InvariantCulture),
                sample.Timestamp.ToString("O", CultureInfo.InvariantCulture),
                sample.Duration?.TotalMilliseconds.ToString("0.###", CultureInfo.InvariantCulture),
                sample.Result,
            ];
        }
    }
}
