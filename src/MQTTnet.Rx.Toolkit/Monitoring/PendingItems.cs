// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Collects items on background threads until the window shows them. The oldest items are dropped when too many wait.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <param name="capacity">The number of items that can wait.</param>
internal sealed class PendingItems<T>(int capacity)
{
    /// <summary>Protects the waiting items.</summary>
    private readonly Lock _gate = new();

    /// <summary>Counts the items dropped since the last take.</summary>
    private long _dropped;

    /// <summary>Stores the waiting items, starting with the oldest.</summary>
    private Queue<T> _items = [];

    /// <summary>Gets the number of waiting items.</summary>
    internal int Count
    {
        get
        {
            lock (_gate)
            {
                return _items.Count;
            }
        }
    }

    /// <summary>Adds an item.</summary>
    /// <param name="item">The item.</param>
    internal void Add(T item)
    {
        lock (_gate)
        {
            _items.Enqueue(item);
            if (_items.Count <= capacity)
            {
                return;
            }

            _ = _items.Dequeue();
            _dropped++;
        }
    }

    /// <summary>Removes the waiting items.</summary>
    /// <param name="dropped">The number of items dropped since the last call.</param>
    /// <returns>The items, starting with the oldest.</returns>
    internal IReadOnlyCollection<T> Take(out long dropped)
    {
        lock (_gate)
        {
            var items = _items;
            dropped = _dropped;
            _items = [];
            _dropped = 0;
            return items;
        }
    }
}
