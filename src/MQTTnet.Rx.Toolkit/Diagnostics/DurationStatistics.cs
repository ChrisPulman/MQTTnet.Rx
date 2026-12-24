// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Collects measured durations and summarizes the latest ones. Callers must not use it concurrently.</summary>
/// <param name="capacity">The number of latest values used for the summary.</param>
internal sealed class DurationStatistics(int capacity)
{
    /// <summary>The part of the values that the median covers.</summary>
    private const double Half = 0.5;

    /// <summary>The part of the values that the 95 % limit covers.</summary>
    private const double NinetyFive = 0.95;

    /// <summary>The part of the values that the 99 % limit covers.</summary>
    private const double NinetyNine = 0.99;

    /// <summary>Stores the latest values, starting with the oldest.</summary>
    private readonly Queue<TimeSpan> _values = [];

    /// <summary>Gets the number of all measured values, including those that the summary no longer uses.</summary>
    internal long Count { get; private set; }

    /// <summary>Adds a value.</summary>
    /// <param name="value">The duration.</param>
    internal void Add(TimeSpan value)
    {
        Count++;
        _values.Enqueue(value);
        if (_values.Count > capacity)
        {
            _ = _values.Dequeue();
        }
    }

    /// <summary>Summarizes the latest values.</summary>
    /// <returns>The summary.</returns>
    internal DurationSummary Summarize()
    {
        if (_values.Count == 0)
        {
            return DurationSummary.Empty;
        }

        var sum = TimeSpan.Zero;
        var differences = TimeSpan.Zero;
        var previous = _values.Peek();
        foreach (var value in _values)
        {
            sum += value;
            differences += (value - previous).Duration();
            previous = value;
        }

        TimeSpan[] sorted = [.. _values];
        Array.Sort(sorted);
        return new(
            Count,
            sorted[0],
            sum / sorted.Length,
            GetPercentile(sorted, Half),
            GetPercentile(sorted, NinetyFive),
            GetPercentile(sorted, NinetyNine),
            sorted[^1],
            differences / Math.Max(1, sorted.Length - 1));
    }

    /// <summary>Gets the smallest value that a part of the values does not exceed.</summary>
    /// <param name="sorted">The values in ascending order.</param>
    /// <param name="part">The part, between zero and one.</param>
    /// <returns>The value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static TimeSpan GetPercentile(TimeSpan[] sorted, double part) => sorted[(int)Math.Ceiling(sorted.Length * part) - 1];
}
