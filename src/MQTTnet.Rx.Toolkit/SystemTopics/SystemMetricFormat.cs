// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Hosting;

namespace MQTTnet.Rx.Toolkit.SystemTopics;

/// <summary>Formats the values of broker metrics.</summary>
internal static class SystemMetricFormat
{
    /// <summary>The unit that Mosquitto adds to its uptime.</summary>
    private const string SecondsSuffix = " seconds";

    /// <summary>The number of milliseconds in a second.</summary>
    private const double MillisecondsPerSecond = 1_000;

    /// <summary>Reads the number of a payload.</summary>
    /// <param name="payload">The payload.</param>
    /// <param name="unit">The unit of the metric.</param>
    /// <returns>The number, or null for text.</returns>
    internal static double? Parse(string payload, SystemMetricUnit unit)
    {
        var text = unit == SystemMetricUnit.Seconds && payload.EndsWith(SecondsSuffix, StringComparison.Ordinal)
            ? payload[..^SecondsSuffix.Length]
            : payload;
        return PayloadInspector.TryParseFiniteNumber(text, out var number) ? number : null;
    }

    /// <summary>Formats a value.</summary>
    /// <param name="payload">The payload.</param>
    /// <param name="number">The number of the payload, or null for text.</param>
    /// <param name="unit">The unit of the metric.</param>
    /// <returns>The value with its unit, or the payload when it is text.</returns>
    internal static string FormatValue(string payload, double? number, SystemMetricUnit unit) => (number, unit) switch
    {
        ({ } bytes, SystemMetricUnit.Bytes) => ByteSize.Format(bytes),
        ({ } seconds, SystemMetricUnit.Seconds) => FormatDuration(payload, seconds),
        ({ } milliseconds, SystemMetricUnit.Milliseconds) => FormatDuration(payload, milliseconds / MillisecondsPerSecond),
        ({ } state, SystemMetricUnit.ConnectionState) => state > 0 ? "Connected" : "Not connected",
        ({ } count, _) => count.ToString("#,0.##", CultureInfo.CurrentCulture),
        _ => payload,
    };

    /// <summary>Formats the difference between two values.</summary>
    /// <param name="previous">The previous number, or null.</param>
    /// <param name="current">The current number, or null.</param>
    /// <param name="unit">The unit of the metric.</param>
    /// <returns>The difference with its sign, or an empty string for text, states and durations.</returns>
    internal static string FormatChange(double? previous, double? current, SystemMetricUnit unit) => (current - previous, unit) switch
    {
        ({ } bytes, SystemMetricUnit.Bytes) => $"{(bytes > 0 ? "+" : string.Empty)}{ByteSize.Format(bytes)}",
        ({ } count, SystemMetricUnit.Count) => count.ToString("+#,0.##;-#,0.##;0", CultureInfo.CurrentCulture),
        _ => string.Empty,
    };

    /// <summary>Formats a duration.</summary>
    /// <param name="payload">The payload, which is used for a value that is no duration.</param>
    /// <param name="seconds">The duration in seconds.</param>
    /// <returns>The days, hours, minutes and seconds.</returns>
    private static string FormatDuration(string payload, double seconds)
    {
        if (seconds < 0 || seconds >= TimeSpan.MaxValue.TotalSeconds)
        {
            return payload;
        }

        var duration = TimeSpan.FromSeconds(seconds);
        return $"{duration.Days:N0} days {duration.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)}";
    }
}
