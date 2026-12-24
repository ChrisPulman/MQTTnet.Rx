// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>
/// Keeps the row selected by the user while a table changes its rows. A table then selects other rows by itself, which must not replace
/// the choice of the user.
/// </summary>
/// <typeparam name="T">The row type.</typeparam>
internal sealed class RowSelection<T>
    where T : class
{
    /// <summary>Tracks whether the rows are changing.</summary>
    private bool _isChanging;

    /// <summary>Gets the row that the user selected last, even when the table does not show it any more.</summary>
    internal T? Selected { get; private set; }

    /// <summary>Gets the row selected in the table. It is null when <see cref="Selected"/> is not shown.</summary>
    internal T? InTable { get; private set; }

    /// <summary>Removes the selection.</summary>
    internal void Clear()
    {
        Selected = null;
        InTable = null;
    }

    /// <summary>Changes the rows and selects the row of the user again.</summary>
    /// <param name="change">Changes the rows.</param>
    /// <param name="find">Finds the row that now stands for the selected one, or returns null when it is not shown.</param>
    internal void Change(Action change, Func<T, T?> find)
    {
        _isChanging = true;
        change();
        InTable = Selected is null ? null : find(Selected);
        Selected = InTable ?? Selected;
        _isChanging = false;
    }

    /// <summary>Accepts a selection reported by the table.</summary>
    /// <param name="row">The row, or null when none is selected.</param>
    /// <returns><see langword="true"/> when the user has changed the selection.</returns>
    internal bool Select(T? row)
    {
        // The table reads this value back, so it must match the row that the table selects itself.
        InTable = row;
        if (_isChanging || ReferenceEquals(Selected, row))
        {
            return false;
        }

        Selected = row;
        return true;
    }
}
