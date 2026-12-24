// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Statistics;

/// <summary>Formats sizes, rates and times for the user.</summary>
internal static class RateText
{
    /// <summary>The factor between two size units.</summary>
    private const double UnitFactor = 1024;

    /// <summary>The value from which a decimal place adds nothing.</summary>
    private const double WholeNumber = 100;

    /// <summary>The names of the size units.</summary>
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    /// <summary>Formats a number of messages.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The text, with two decimal places for small numbers.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string FormatCount(double value) => value.ToString(value < WholeNumber ? "#,0.##" : "N0", CultureInfo.CurrentCulture);

    /// <summary>Formats a number of bytes.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The text with a unit.</returns>
    internal static string FormatBytes(double value)
    {
        var unit = 0;
        while (value >= UnitFactor && unit < Units.Length - 1)
        {
            value /= UnitFactor;
            unit++;
        }

        return $"{value.ToString(value < WholeNumber && unit > 0 ? "0.#" : "N0", CultureInfo.CurrentCulture)} {Units[unit]}";
    }

    /// <summary>Formats a time span.</summary>
    /// <param name="value">The time span.</param>
    /// <returns>The text with the unit that fits best.</returns>
    internal static string FormatTime(TimeSpan value) => value switch
    {
        { TotalMilliseconds: < 1 } => "< 1 ms",
        { TotalSeconds: < 1 } => string.Create(CultureInfo.CurrentCulture, $"{value.TotalMilliseconds:N0} ms"),
        { TotalMinutes: < 1 } => string.Create(CultureInfo.CurrentCulture, $"{value.TotalSeconds:0.#} s"),
        { TotalHours: < 1, Seconds: 0 } => string.Create(CultureInfo.CurrentCulture, $"{value.Minutes} min"),
        { TotalHours: < 1 } => string.Create(CultureInfo.CurrentCulture, $"{value.Minutes} min {value.Seconds} s"),
        { TotalDays: < 1 } => string.Create(CultureInfo.CurrentCulture, $"{value.Hours} h {value.Minutes} min"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{value.Days} d {value.Hours} h"),
    };
}
