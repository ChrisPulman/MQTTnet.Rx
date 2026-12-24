// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Formats a number of bytes with a suitable unit.</summary>
internal static class ByteSize
{
    /// <summary>The factor between two units.</summary>
    private const double UnitFactor = 1_024;

    /// <summary>Stores the units above one byte.</summary>
    private static readonly string[] Units = ["KB", "MB", "GB", "TB"];

    /// <summary>Formats a size.</summary>
    /// <param name="bytes">The number of bytes.</param>
    /// <returns>The number in the language of the user, followed by the unit.</returns>
    internal static string Format(double bytes)
    {
        if (Math.Abs(bytes) < UnitFactor)
        {
            return $"{bytes:N0} B";
        }

        var unit = 0;
        var size = bytes / UnitFactor;
        while (Math.Abs(size) >= UnitFactor && unit < Units.Length - 1)
        {
            size /= UnitFactor;
            unit++;
        }

        return $"{size:N1} {Units[unit]}";
    }
}
