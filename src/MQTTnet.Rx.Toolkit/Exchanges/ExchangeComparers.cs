// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Controls;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Provides the sort order of the exchange table.</summary>
internal static class ExchangeComparers
{
    /// <summary>Gets the order by client identifier.</summary>
    public static IComparer Client { get; } = ByText(static row => row.First.ClientId);

    /// <summary>Gets the order by direction.</summary>
    public static IComparer Direction { get; } = ByText(static row => row.DirectionText);

    /// <summary>Gets the order by duration.</summary>
    public static IComparer Duration { get; } = new RowComparer<ExchangeRow>(static (x, y) => x.Duration.CompareTo(y.Duration));

    /// <summary>Gets the order by problem.</summary>
    public static IComparer Findings { get; } = ByText(static row => row.FindingsText);

    /// <summary>Gets the order by packet identifier.</summary>
    public static IComparer Identifier { get; } =
        new RowComparer<ExchangeRow>(static (x, y) => Comparer<ushort?>.Default.Compare(x.First.PacketIdentifier, y.First.PacketIdentifier));

    /// <summary>Gets the order by kind.</summary>
    public static IComparer Name { get; } = ByText(static row => row.Name);

    /// <summary>Gets the order by observer.</summary>
    public static IComparer Source { get; } = ByText(static row => row.First.Source);

    /// <summary>Gets the order by state.</summary>
    public static IComparer State { get; } = ByText(static row => row.StateText);

    /// <summary>Gets the order of the first packets.</summary>
    public static IComparer Time { get; } = new RowComparer<ExchangeRow>(static (x, y) => x.Id.CompareTo(y.Id));

    /// <summary>Gets the order by topic.</summary>
    public static IComparer Topic { get; } = ByText(static row => row.First.Topic);

    /// <summary>Creates an order in the user's language.</summary>
    /// <param name="getValue">Gets the compared value.</param>
    /// <returns>The order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static RowComparer<ExchangeRow> ByText(Func<ExchangeRow, string> getValue) =>
        new((x, y) => string.Compare(getValue(x), getValue(y), StringComparison.CurrentCulture));
}
