// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Creates the sort order of the columns of a table that is read again and again.</summary>
/// <typeparam name="T">The entry type.</typeparam>
internal static class LiveRowComparer<T>
    where T : class
{
    /// <summary>Creates an order by text in the language of the user.</summary>
    /// <param name="getText">Selects the text of an entry.</param>
    /// <returns>The order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IComparer ByText(Func<T, string> getText) =>
        new RowComparer<LiveRow<T>>((x, y) => string.Compare(getText(x.Data), getText(y.Data), StringComparison.CurrentCulture));

    /// <summary>Creates an order by a value.</summary>
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="getValue">Selects the value of an entry.</param>
    /// <returns>The order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IComparer ByValue<TValue>(Func<T, TValue> getValue)
        where TValue : IComparable<TValue> =>
        new RowComparer<LiveRow<T>>((x, y) => getValue(x.Data).CompareTo(getValue(y.Data)));
}
