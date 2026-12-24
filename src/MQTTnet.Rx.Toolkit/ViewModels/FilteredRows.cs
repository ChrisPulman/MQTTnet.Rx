// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows changing values in rows that are reused, also after a filter has hidden them.</summary>
/// <typeparam name="T">The type of the values, which must compare by value.</typeparam>
/// <param name="getKey">Selects the text that identifies a row.</param>
internal sealed class FilteredRows<T>(Func<T, string> getKey)
    where T : class
{
    /// <summary>Stores the rows by key, including the rows hidden by a filter.</summary>
    private readonly Dictionary<string, LiveRow<T>> _known = [with(StringComparer.Ordinal)];

    /// <summary>Gets the visible rows.</summary>
    internal RowCollection<LiveRow<T>> Rows { get; } = [];

    /// <summary>Removes every row.</summary>
    internal void Clear()
    {
        _known.Clear();
        Rows.ReplaceAll([]);
    }

    /// <summary>Shows new values. The table is only rebuilt when a row appears, disappears or moves.</summary>
    /// <param name="values">The values of the visible rows in display order.</param>
    internal void Update(IReadOnlyList<T> values)
    {
        List<LiveRow<T>> rows = [with(values.Count)];
        var isChanged = values.Count != Rows.Count;
        foreach (var value in values)
        {
            var key = getKey(value);
            if (_known.TryGetValue(key, out var row))
            {
                row.Data = value;
            }
            else
            {
                row = new(key, value);
                _known.Add(key, row);
            }

            isChanged = isChanged || !ReferenceEquals(Rows[rows.Count], row);
            rows.Add(row);
        }

        if (isChanged)
        {
            Rows.ReplaceAll(rows);
        }
    }
}
