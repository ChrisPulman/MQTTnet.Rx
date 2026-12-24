// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>
/// Keeps the newest rows of a table, shows those that match a filter and remembers the selected row. Members must be used on the UI
/// thread.
/// </summary>
/// <typeparam name="T">The row type.</typeparam>
/// <param name="capacity">The number of kept rows.</param>
internal sealed class FilteredRows<T>(int capacity)
    where T : class
{
    /// <summary>Stores the number of new rows from which the table is replaced, because single insertions would take longer.</summary>
    internal const int ReplaceThreshold = 100;

    /// <summary>Stores all kept rows, starting with the oldest.</summary>
    private readonly Queue<T> _rows = [];

    /// <summary>Tracks whether the rows are changing. The table then reports selections that the user did not make.</summary>
    private bool _isChanging;

    /// <summary>Determines whether a row is shown.</summary>
    private Predicate<T> _matches = static _ => true;

    /// <summary>Gets the matching rows, starting with the newest.</summary>
    internal RowCollection<T> Visible { get; } = [];

    /// <summary>Gets the number of kept rows, including those that are not shown.</summary>
    internal int Count => _rows.Count;

    /// <summary>Gets the number of rows that were removed to make room for newer ones.</summary>
    internal long Removed { get; private set; }

    /// <summary>Gets the row that the user selected last, even when the table does not show it any more.</summary>
    internal T? Selected { get; private set; }

    /// <summary>Gets the row selected in the table. It is null when <see cref="Selected"/> is not shown.</summary>
    internal T? TableSelection { get; private set; }

    /// <summary>Adds rows and removes the oldest ones when the table is full.</summary>
    /// <param name="rows">The new rows, starting with the oldest.</param>
    internal void Add(IReadOnlyCollection<T> rows)
    {
        _isChanging = true;
        foreach (var row in rows)
        {
            _rows.Enqueue(row);
        }

        if (rows.Count > ReplaceThreshold)
        {
            RemoveExcess(static _ => { });
            Show();
        }
        else
        {
            Insert(rows);
            RemoveExcess(RemoveLast);
        }

        EndChange();
    }

    /// <summary>Changes the filter and applies it to the kept rows.</summary>
    /// <param name="matches">Determines whether a row is shown.</param>
    internal void Filter(Predicate<T> matches)
    {
        _isChanging = true;
        _matches = matches;
        Show();
        EndChange();
    }

    /// <summary>Removes every row and the selection.</summary>
    internal void Clear()
    {
        _isChanging = true;
        _rows.Clear();
        Visible.Clear();
        Removed = 0;
        Selected = null;
        EndChange();
    }

    /// <summary>Selects a row on behalf of the user.</summary>
    /// <param name="row">The row, or null to select none.</param>
    /// <returns><see langword="true"/> when the selection has changed.</returns>
    internal bool Select(T? row)
    {
        // The table reads this value back, so it must match the row that the table selects itself.
        TableSelection = row;
        if (_isChanging || ReferenceEquals(Selected, row))
        {
            return false;
        }

        Selected = row;
        return true;
    }

    /// <summary>Lets the table select the row of the user again.</summary>
    private void EndChange()
    {
        TableSelection = Selected is not null && Visible.Contains(Selected) ? Selected : null;
        _isChanging = false;
    }

    /// <summary>Inserts the matching rows at the start of the table.</summary>
    /// <param name="rows">The new rows, starting with the oldest.</param>
    private void Insert(IReadOnlyCollection<T> rows)
    {
        foreach (var row in rows)
        {
            if (_matches(row))
            {
                Visible.Insert(0, row);
            }
        }
    }

    /// <summary>Removes the oldest rows until the limit is met.</summary>
    /// <param name="onRemoved">Receives each removed row.</param>
    private void RemoveExcess(Action<T> onRemoved)
    {
        while (_rows.Count > capacity)
        {
            onRemoved(_rows.Dequeue());
            Removed++;
        }
    }

    /// <summary>Removes a row from the end of the table, where the oldest row is, if the table shows it.</summary>
    /// <param name="row">The row.</param>
    private void RemoveLast(T row)
    {
        if (Visible.Count > 0 && ReferenceEquals(Visible[^1], row))
        {
            Visible.RemoveAt(Visible.Count - 1);
        }
    }

    /// <summary>Replaces the shown rows with the matching ones.</summary>
    private void Show()
    {
        List<T> visible = [];
        foreach (var row in _rows)
        {
            if (_matches(row))
            {
                visible.Add(row);
            }
        }

        visible.Reverse();
        Visible.ReplaceAll(visible);
    }
}
