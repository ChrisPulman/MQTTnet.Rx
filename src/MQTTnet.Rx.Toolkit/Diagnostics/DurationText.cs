// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Formats measured durations.</summary>
internal static class DurationText
{
    /// <summary>Formats a duration with the unit that suits its size.</summary>
    /// <param name="duration">The duration.</param>
    /// <returns>The text, such as <c>12.3 ms</c>, <c>1.25 s</c> or <c>3.5 min</c>.</returns>
    internal static string Format(TimeSpan duration) => duration switch
    {
        { TotalSeconds: < 1 } => string.Create(CultureInfo.CurrentCulture, $"{duration.TotalMilliseconds:0.0} ms"),
        { TotalMinutes: < 1 } => string.Create(CultureInfo.CurrentCulture, $"{duration.TotalSeconds:0.00} s"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{duration.TotalMinutes:0.0} min"),
    };
}
