// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Discovery;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Supplies the sort orders of the discovery tables.</summary>
internal static class DiscoveryRowComparers
{
    /// <summary>Gets the order of brokers by detail.</summary>
    public static IComparer BrokerDetail { get; } = new RowComparer<DiscoveredBroker>(static (x, y) => CompareText(x.Detail, y.Detail));

    /// <summary>Gets the order of brokers by host.</summary>
    public static IComparer BrokerHost { get; } = new RowComparer<DiscoveredBroker>(static (x, y) => CompareText(x.Host, y.Host));

    /// <summary>Gets the order of brokers by name.</summary>
    public static IComparer BrokerName { get; } = new RowComparer<DiscoveredBroker>(static (x, y) => CompareText(x.Name, y.Name));

    /// <summary>Gets the order of brokers by port.</summary>
    public static IComparer BrokerPort { get; } = new RowComparer<DiscoveredBroker>(static (x, y) => x.Port.CompareTo(y.Port));

    /// <summary>Gets the order of brokers by the search that found them.</summary>
    public static IComparer BrokerSource { get; } = new RowComparer<DiscoveredBroker>(static (x, y) => CompareText(x.Source, y.Source));

    /// <summary>Gets the order of brokers by transport.</summary>
    public static IComparer BrokerTransport { get; } = new RowComparer<DiscoveredBroker>(static (x, y) => x.Transport.CompareTo(y.Transport));

    /// <summary>Compares two texts in the order that the user expects.</summary>
    /// <param name="x">The first text.</param>
    /// <param name="y">The second text.</param>
    /// <returns>The order, where numbers inside the texts are compared by value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int CompareText(string x, string y) =>
        CultureInfo.CurrentCulture.CompareInfo.Compare(x, y, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
}
