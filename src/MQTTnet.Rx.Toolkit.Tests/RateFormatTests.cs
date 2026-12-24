// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Toolkit.Statistics;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the numbers shown by the statistics and the ends of the chart axes.</summary>
public sealed class RateFormatTests
{
    /// <summary>Checks that a size uses the unit that fits best.</summary>
    /// <param name="value">The number of bytes.</param>
    /// <param name="text">The expected text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(0, "0 B")]
    [Arguments(12.4, "12 B")]
    [Arguments(1023, "1023 B")]
    [Arguments(1536, "1.5 KB")]
    [Arguments(204_800, "200 KB")]
    [Arguments(1_048_576, "1 MB")]
    [Arguments(5.62949953421312E+15, "5120 TB")]
    public async Task SizesHaveUnitsAsync(double value, string text) =>
        await Assert.That(RemoveSeparators(RateText.FormatBytes(value))).IsEqualTo(text);

    /// <summary>Checks that only small counts have decimal places.</summary>
    /// <param name="value">The number of messages.</param>
    /// <param name="text">The expected text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(0, "0")]
    [Arguments(0.125, "0.13")]
    [Arguments(99.5, "99.5")]
    [Arguments(1234.6, "1235")]
    public async Task CountsAreShortAsync(double value, string text) =>
        await Assert.That(RemoveSeparators(RateText.FormatCount(value))).IsEqualTo(text);

    /// <summary>Checks that a time uses the unit that fits best.</summary>
    /// <param name="value">The time.</param>
    /// <param name="text">The expected text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("00:00:00.0004", "< 1 ms")]
    [Arguments("00:00:00.250", "250 ms")]
    [Arguments("00:00:18.8", "18.8 s")]
    [Arguments("00:05:00", "5 min")]
    [Arguments("00:01:30", "1 min 30 s")]
    [Arguments("02:05:00", "2 h 5 min")]
    [Arguments("1.03:00:00", "1 d 3 h")]
    public async Task TimesHaveUnitsAsync(string value, string text) =>
        await Assert.That(RateText.FormatTime(TimeSpan.Parse(value, CultureInfo.InvariantCulture)).Replace(',', '.')).IsEqualTo(text);

    /// <summary>Checks that an axis ends at a round number in the unit of its values.</summary>
    /// <param name="largest">The largest value.</param>
    /// <param name="isBytes">Whether the value is a number of bytes.</param>
    /// <param name="maximum">The expected axis end.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(0, false, 1)]
    [Arguments(1, true, 1)]
    [Arguments(10, false, 10)]
    [Arguments(13, false, 20)]
    [Arguments(43, false, 50)]
    [Arguments(612, false, 1000)]
    [Arguments(1300, false, 2000)]
    [Arguments(700, true, 1000)]
    [Arguments(1300, true, 2048)]
    [Arguments(3_145_728, true, 5_242_880)]
    public async Task AxesEndAtRoundNumbersAsync(double largest, bool isBytes, double maximum) =>
        await Assert.That(RateScale.GetMaximum(largest, isBytes)).IsEqualTo(maximum);

    /// <summary>Makes a number independent of the user's language.</summary>
    /// <param name="text">The number.</param>
    /// <returns>The number without group separators and with a decimal point.</returns>
    private static string RemoveSeparators(string text)
    {
        var format = CultureInfo.CurrentCulture.NumberFormat;
        return text.Replace(format.NumberGroupSeparator, string.Empty, StringComparison.Ordinal).Replace(format.NumberDecimalSeparator, ".", StringComparison.Ordinal);
    }
}
