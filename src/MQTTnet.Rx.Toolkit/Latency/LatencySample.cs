// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using MQTTnet.Rx.Toolkit.Controls;

namespace MQTTnet.Rx.Toolkit.Latency;

/// <summary>Stores one measurement.</summary>
/// <param name="Number">The number of the measurement, starting with 1.</param>
/// <param name="Timestamp">The local time of the request.</param>
/// <param name="Duration">The time until the answer, or null when no answer arrived.</param>
/// <param name="Result">The outcome in words.</param>
internal sealed record LatencySample(long Number, DateTimeOffset Timestamp, TimeSpan? Duration, string Result)
{
    /// <summary>Gets the order by duration. Lost answers come first.</summary>
    public static IComparer ByDuration { get; } = new RowComparer<LatencySample>(static (x, y) => Nullable.Compare(x.Duration, y.Duration));

    /// <summary>Gets the order by number.</summary>
    public static IComparer ByNumber { get; } = new RowComparer<LatencySample>(static (x, y) => x.Number.CompareTo(y.Number));

    /// <summary>Gets the order by outcome.</summary>
    public static IComparer ByResult { get; } = new RowComparer<LatencySample>(static (x, y) => string.Compare(x.Result, y.Result, StringComparison.CurrentCulture));

    /// <summary>Gets the duration with its unit, or an empty text.</summary>
    public string DurationText => Duration is { } duration ? Diagnostics.DurationText.Format(duration) : string.Empty;

    /// <summary>Gets a value indicating whether no answer arrived.</summary>
    public bool IsLost => Duration is null;
}
