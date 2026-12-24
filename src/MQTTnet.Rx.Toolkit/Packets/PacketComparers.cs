// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Controls;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Provides the sort order of the packet table.</summary>
internal static class PacketComparers
{
    /// <summary>Gets the order by client identifier.</summary>
    public static IComparer Client { get; } = ByText(static entry => entry.ClientId);

    /// <summary>Gets the order by direction.</summary>
    public static IComparer Direction { get; } = ByText(static entry => entry.DirectionText);

    /// <summary>Gets the order by the flag of repeated messages.</summary>
    public static IComparer Duplicate { get; } = ByText(static entry => entry.DuplicateText);

    /// <summary>Gets the order by packet identifier. Packets without an identifier come first.</summary>
    public static IComparer Identifier { get; } = ByNumber(static entry => entry.PacketIdentifier ?? 0);

    /// <summary>Gets the order by size.</summary>
    public static IComparer Length { get; } = ByNumber(static entry => entry.Length ?? 0);

    /// <summary>Gets the order by packet type.</summary>
    public static IComparer Name { get; } = ByText(static entry => entry.Name);

    /// <summary>Gets the order by quality of service.</summary>
    public static IComparer QualityOfService { get; } = ByText(static entry => entry.QualityOfService);

    /// <summary>Gets the order by reason code.</summary>
    public static IComparer Reason { get; } = ByText(static entry => entry.ReasonText);

    /// <summary>Gets the order by the retain flag.</summary>
    public static IComparer Retain { get; } = ByText(static entry => entry.RetainText);

    /// <summary>Gets the order by observer.</summary>
    public static IComparer Source { get; } = ByText(static entry => entry.Source);

    /// <summary>Gets the order of observation, which also separates packets with the same time.</summary>
    public static IComparer Time { get; } = ByNumber(static entry => entry.Sequence);

    /// <summary>Gets the order by topic.</summary>
    public static IComparer Topic { get; } = ByText(static entry => entry.Topic);

    /// <summary>Creates a numeric order.</summary>
    /// <param name="getValue">Gets the compared value.</param>
    /// <returns>The order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static RowComparer<PacketEntry> ByNumber(Func<PacketEntry, long> getValue) => new((x, y) => getValue(x).CompareTo(getValue(y)));

    /// <summary>Creates an order in the user's language.</summary>
    /// <param name="getValue">Gets the compared value.</param>
    /// <returns>The order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static RowComparer<PacketEntry> ByText(Func<PacketEntry, string> getValue) =>
        new((x, y) => string.Compare(getValue(x), getValue(y), StringComparison.CurrentCulture));
}
