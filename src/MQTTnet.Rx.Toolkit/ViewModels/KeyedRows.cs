// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Contains the rows of a table by key. Its members belong to the UI thread.</summary>
/// <typeparam name="T">The type of the values of a row.</typeparam>
internal sealed class KeyedRows<T>
    where T : class
{
    /// <summary>Stores the rows by key.</summary>
    private readonly Dictionary<string, LiveRow<T>> _byKey = [with(StringComparer.Ordinal)];

    /// <summary>Gets the rows.</summary>
    internal ObservableCollection<LiveRow<T>> Rows { get; } = [];

    /// <summary>Removes every row.</summary>
    internal void Clear()
    {
        _byKey.Clear();
        Rows.Clear();
    }

    /// <summary>Adds a row at a position, or moves the row with the same key there and replaces its values.</summary>
    /// <param name="index">The position.</param>
    /// <param name="key">The key.</param>
    /// <param name="data">The values.</param>
    internal void Place(int index, string key, T data)
    {
        if (!_byKey.TryGetValue(key, out var row))
        {
            row = new(key, data);
            _byKey.Add(key, row);
            Rows.Insert(index, row);
            return;
        }

        row.Data = data;
        if (ReferenceEquals(Rows[index], row))
        {
            return;
        }

        _ = Rows.Remove(row);
        Rows.Insert(index, row);
    }

    /// <summary>Removes a row.</summary>
    /// <param name="key">The key.</param>
    internal void Remove(string key)
    {
        if (_byKey.Remove(key, out var row))
        {
            _ = Rows.Remove(row);
        }
    }

    /// <summary>Removes the rows that a new list does not contain.</summary>
    /// <param name="keys">The keys of the new list.</param>
    internal void RemoveOthers(HashSet<string> keys)
    {
        for (var index = Rows.Count - 1; index >= 0; index--)
        {
            var key = Rows[index].Key;
            if (keys.Contains(key))
            {
                continue;
            }

            _ = _byKey.Remove(key);
            Rows.RemoveAt(index);
        }
    }

    /// <summary>Adds a row at the end, or replaces the values of the row with the same key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="data">The values.</param>
    internal void Set(string key, T data)
    {
        if (_byKey.TryGetValue(key, out var row))
        {
            row.Data = data;
            return;
        }

        Place(Rows.Count, key, data);
    }
}
