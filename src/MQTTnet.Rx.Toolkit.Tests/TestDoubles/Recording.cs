// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Stores observed values and lets a test wait for one of them.</summary>
/// <typeparam name="T">The value type.</typeparam>
internal sealed class Recording<T> : IDisposable
{
    /// <summary>Protects the values and the waiting tests.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the subscription to the observed sequence.</summary>
    private readonly IDisposable? _subscription;

    /// <summary>Stores the tests that wait for a value.</summary>
    private readonly List<(Predicate<T> Matches, TaskCompletionSource<T> Found)> _waiters = [];

    /// <summary>Stores the values.</summary>
    private T[] _items = [];

    /// <summary>Initializes a new instance of the <see cref="Recording{T}"/> class for values added by a test double.</summary>
    internal Recording()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Recording{T}"/> class for a sequence.</summary>
    /// <param name="source">The observed sequence.</param>
    internal Recording(IObservable<T> source) => _subscription = source.SubscribePrimitives(Add);

    /// <summary>Gets the values in the order of their arrival.</summary>
    internal T[] Items
    {
        get
        {
            lock (_gate)
            {
                return _items;
            }
        }
    }

    /// <summary>Gets the latest value.</summary>
    internal T Last => Items[^1];

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscription?.Dispose();

    /// <summary>Stores a value.</summary>
    /// <param name="value">The value.</param>
    internal void Add(T value)
    {
        lock (_gate)
        {
            _items = [.. _items, value];
            foreach (var (matches, found) in _waiters)
            {
                if (matches(value))
                {
                    _ = found.TrySetResult(value);
                }
            }
        }
    }

    /// <summary>Determines whether a value has been observed.</summary>
    /// <param name="matches">Identifies the value.</param>
    /// <returns><see langword="true"/> when at least one value matches.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool Contains(Predicate<T> matches) => Array.Exists(Items, matches);

    /// <summary>Waits for a value that has been observed or will be observed.</summary>
    /// <param name="matches">Identifies the value.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The first matching value.</returns>
    internal async Task<T> WaitForAsync(Predicate<T> matches, CancellationToken cancellationToken)
    {
        var found = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            var index = Array.FindIndex(_items, matches);
            if (index >= 0)
            {
                return _items[index];
            }

            _waiters.Add((matches, found));
        }

        return await found.Task.WaitAsync(cancellationToken);
    }
}
