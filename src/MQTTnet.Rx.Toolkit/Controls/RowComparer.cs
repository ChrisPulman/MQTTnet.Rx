// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>
/// Compares two rows of a table by one of their values. The table can sort by a property name on its own, but only through reflection
/// that a Native AOT build does not support.
/// </summary>
/// <typeparam name="TRow">The row type.</typeparam>
/// <param name="comparison">Compares the values.</param>
internal sealed class RowComparer<TRow>(Comparison<TRow> comparison) : IComparer
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Compare(object? x, object? y) => comparison((TRow)x!, (TRow)y!);
}
