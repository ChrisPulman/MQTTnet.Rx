// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Summarizes measured durations.</summary>
/// <param name="Count">The number of measured values.</param>
/// <param name="Minimum">The shortest duration.</param>
/// <param name="Average">The mean duration.</param>
/// <param name="Median">The duration that half of the values do not exceed.</param>
/// <param name="Percentile95">The duration that 95 % of the values do not exceed.</param>
/// <param name="Percentile99">The duration that 99 % of the values do not exceed.</param>
/// <param name="Maximum">The longest duration.</param>
/// <param name="Jitter">The mean difference between two successive values.</param>
internal sealed record DurationSummary(
    long Count,
    TimeSpan Minimum,
    TimeSpan Average,
    TimeSpan Median,
    TimeSpan Percentile95,
    TimeSpan Percentile99,
    TimeSpan Maximum,
    TimeSpan Jitter)
{
    /// <summary>Gets the summary of no values.</summary>
    internal static DurationSummary Empty { get; } =
        new(0, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);
}
