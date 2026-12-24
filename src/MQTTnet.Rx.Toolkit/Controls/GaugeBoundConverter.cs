// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Data.Converters;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Converts a gauge bound to the decimal range of a numeric editor and back.</summary>
/// <param name="fallback">The bound used while the editor is empty.</param>
internal sealed class GaugeBoundConverter(double fallback) : IValueConverter
{
    /// <summary>The upper bound used while its editor is empty.</summary>
    private const double DefaultMaximum = 100;

    /// <summary>Gets the converter for the lower bound.</summary>
    public static GaugeBoundConverter Minimum { get; } = new(0);

    /// <summary>Gets the converter for the upper bound.</summary>
    public static GaugeBoundConverter Maximum { get; } = new(DefaultMaximum);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        ToEditorValue(value is double bound ? bound : fallback);

    /// <inheritdoc/>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is decimal bound ? (double)bound : fallback;

    /// <summary>Limits a gauge bound to the range of <see cref="decimal"/>.</summary>
    /// <param name="value">The gauge bound.</param>
    /// <returns>The value for the editor, or zero for a value that is not a number.</returns>
    internal static decimal ToEditorValue(double value)
    {
        if (double.IsNaN(value))
        {
            return 0;
        }

        if (value >= (double)decimal.MaxValue)
        {
            return decimal.MaxValue;
        }

        return value <= (double)decimal.MinValue ? decimal.MinValue : (decimal)value;
    }
}
