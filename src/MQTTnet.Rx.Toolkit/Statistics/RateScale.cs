// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Statistics;

/// <summary>Chooses the upper end of a chart axis.</summary>
internal static class RateScale
{
    /// <summary>The factor between two size units.</summary>
    private const double UnitFactor = 1024;

    /// <summary>The second possible first digit of an axis end.</summary>
    private const double Two = 2;

    /// <summary>The third possible first digit of an axis end.</summary>
    private const double Five = 5;

    /// <summary>The base of the axis steps.</summary>
    private const double Ten = 10;

    /// <summary>Finds a round number that is not smaller than the largest value.</summary>
    /// <param name="largest">The largest value.</param>
    /// <param name="isBytes">Whether the value is a number of bytes, whose units are multiples of 1024.</param>
    /// <returns>The axis end, which is at least one.</returns>
    internal static double GetMaximum(double largest, bool isBytes)
    {
        if (largest <= 1)
        {
            return 1;
        }

        var unit = isBytes ? Math.Pow(UnitFactor, Math.Floor(Math.Log(largest, UnitFactor))) : 1;
        var step = unit * Math.Pow(Ten, Math.Floor(Math.Log10(largest / unit)));
        return step * (largest / step) switch
        {
            <= 1 => 1,
            <= Two => Two,
            <= Five => Five,
            _ => Ten,
        };
    }
}
