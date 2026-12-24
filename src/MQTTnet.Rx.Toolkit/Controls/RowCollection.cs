// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>A table source that can replace all of its rows with a single notification.</summary>
/// <typeparam name="T">The row type.</typeparam>
internal sealed class RowCollection<T> : ObservableCollection<T>
{
    /// <summary>Replaces every row.</summary>
    /// <param name="rows">The new rows in display order.</param>
    internal void ReplaceAll(IEnumerable<T> rows)
    {
        Items.Clear();
        foreach (var row in rows)
        {
            Items.Add(row);
        }

        OnPropertyChanged(new(nameof(Count)));
        OnPropertyChanged(new("Item[]"));
        OnCollectionChanged(new(NotifyCollectionChangedAction.Reset));
    }
}
