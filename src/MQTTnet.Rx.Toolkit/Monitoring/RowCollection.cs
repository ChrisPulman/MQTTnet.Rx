// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>The rows of a table that can replace all of its content with one notification.</summary>
/// <typeparam name="T">The row type.</typeparam>
internal sealed class RowCollection<T> : ObservableCollection<T>
{
    /// <summary>Replaces all rows. The table keeps its sort order, its selection and its scroll position.</summary>
    /// <param name="rows">The new rows.</param>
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
