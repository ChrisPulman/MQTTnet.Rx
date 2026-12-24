// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows a list that is read again and again. Rows stay in the table while their entry exists, so that the selection remains.</summary>
/// <typeparam name="T">The entry type, which must compare by value.</typeparam>
/// <param name="getKey">Selects the text that identifies an entry.</param>
internal sealed partial class LiveTable<T>(Func<T, string> getKey) : ViewModelBase
    where T : class
{
    /// <summary>Stores the rows by the key of their entry.</summary>
    private readonly KeyedRows<T> _rows = new();

    /// <summary>Stores the number of all entries, for the title of the table.</summary>
    [Reactive]
    private int _count;

    /// <summary>Stores an explanation of missing entries.</summary>
    [Reactive]
    private string _note = string.Empty;

    /// <summary>Stores the selected row.</summary>
    [Reactive]
    private LiveRow<T>? _selected;

    /// <summary>Gets the rows.</summary>
    public ObservableCollection<LiveRow<T>> Rows => _rows.Rows;

    /// <summary>Shows the current entries.</summary>
    /// <param name="items">The entries. Each key occurs once.</param>
    /// <param name="count">The number of all entries, including the ones that are not shown.</param>
    /// <param name="note">An explanation of the missing entries, or an empty string.</param>
    internal void Show(IReadOnlyList<T> items, int count, string note)
    {
        var selected = Selected;
        Count = count;
        Note = note;
        var keys = new string[items.Count];
        for (var index = 0; index < keys.Length; index++)
        {
            keys[index] = getKey(items[index]);
        }

        HashSet<string> present = [with(StringComparer.Ordinal), .. keys];
        _rows.RemoveOthers(present);
        for (var index = 0; index < keys.Length; index++)
        {
            _rows.Place(index, keys[index], items[index]);
        }

        // A grid selects a neighbour when the selected row is removed or moved, but the buttons must act only on a row that the user has chosen.
        Selected = selected is not null && present.Contains(selected.Key) ? selected : null;
    }
}
