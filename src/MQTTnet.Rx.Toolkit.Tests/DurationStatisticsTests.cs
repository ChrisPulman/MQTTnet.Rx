// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Diagnostics;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the summary and the texts of durations.</summary>
public sealed class DurationStatisticsTests
{
    /// <summary>Checks the summary of an empty and of a single measurement.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FewValuesAreSummarizedAsync()
    {
        var statistics = new DurationStatistics(1);
        await Assert.That(statistics.Summarize()).IsEqualTo(DurationSummary.Empty);
        var value = TimeSpan.FromSeconds(1);
        statistics.Add(value);
        await Assert.That(statistics.Summarize()).IsEqualTo(new(1, value, value, value, value, value, value, TimeSpan.Zero));
    }

    /// <summary>Checks that the summary uses only the latest values.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LatestValuesAreSummarizedAsync()
    {
        const int capacity = 100;
        const double average = 50.5;
        const int median = 50;
        const int limit95 = 95;
        const int limit99 = 99;
        var statistics = new DurationStatistics(capacity);
        statistics.Add(TimeSpan.FromHours(1));
        for (var value = 1; value <= capacity; value++)
        {
            statistics.Add(TimeSpan.FromMilliseconds(value));
        }

        await Assert.That(statistics.Summarize()).IsEqualTo(new(
            capacity + 1,
            TimeSpan.FromMilliseconds(1),
            TimeSpan.FromMilliseconds(average),
            TimeSpan.FromMilliseconds(median),
            TimeSpan.FromMilliseconds(limit95),
            TimeSpan.FromMilliseconds(limit99),
            TimeSpan.FromMilliseconds(capacity),
            TimeSpan.FromMilliseconds(1)));
    }

    /// <summary>Checks that the unit follows the size.</summary>
    /// <param name="milliseconds">The duration in milliseconds.</param>
    /// <param name="text">The expected text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(0.04, "0.0 ms")]
    [Arguments(12.34, "12.3 ms")]
    [Arguments(1250, "1.25 s")]
    [Arguments(210_000, "3.5 min")]
    public async Task UnitFollowsSizeAsync(double milliseconds, string text) =>
        await Assert.That(DurationText.Format(TimeSpan.FromMilliseconds(milliseconds))).IsEqualTo(text);
}
