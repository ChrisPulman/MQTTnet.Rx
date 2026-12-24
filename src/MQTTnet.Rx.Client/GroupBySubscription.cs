// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives.Disposables;
#if REACTIVE_SHIM
using RxLinq = System.Reactive.Linq;
#else
using RxLinq = MQTTnet.Rx.Client.Linq;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Distributes the elements of a source to one live group per key.</summary>
/// <typeparam name="TKey">The group key type.</typeparam>
/// <typeparam name="T">The element type.</typeparam>
/// <param name="observer">The observer receiving newly created groups.</param>
/// <param name="keySelector">The function that selects a key for each element.</param>
/// <remarks>The source stays subscribed until the observer and every group subscriber are disposed.</remarks>
internal sealed class GroupBySubscription<TKey, T>(
    IObserver<RxLinq.IGroupedObservable<TKey, T>> observer,
    Func<T, TKey> keySelector) : IObserver<T>, IDisposable
    where TKey : notnull
{
    /// <summary>Serializes the source notifications.</summary>
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Stores live groups by key.</summary>
    private readonly Dictionary<TKey, Group> _groups = [];

    /// <summary>Owns the source subscription.</summary>
    private readonly SingleDisposable _source = new();

    /// <summary>The number of subscriptions that need the source.</summary>
    private int _references = 1;

    /// <summary>One after the subscription to the groups ended.</summary>
    private int _isDisposed;

    /// <summary>Ends the subscription to the groups. Groups with subscribers stay live.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 0)
        {
            Release();
        }
    }

    /// <inheritdoc/>
    public void OnCompleted()
    {
        lock (_gate)
        {
            foreach (var group in _groups.Values)
            {
                group.Elements.OnCompleted();
            }

            observer.OnCompleted();
        }
    }

    /// <inheritdoc/>
    public void OnError(Exception error)
    {
        lock (_gate)
        {
            foreach (var group in _groups.Values)
            {
                group.Elements.OnError(error);
            }

            observer.OnError(error);
        }
    }

    /// <inheritdoc/>
    public void OnNext(T value)
    {
        lock (_gate)
        {
            var key = keySelector(value);
            if (!_groups.TryGetValue(key, out var group))
            {
                if (Volatile.Read(ref _isDisposed) != 0)
                {
                    return;
                }

                group = new(key, this, new());
                _groups.Add(key, group);
                observer.OnNext(group);
            }

            group.Elements.OnNext(value);
        }
    }

    /// <summary>Subscribes to the source.</summary>
    /// <param name="source">The source.</param>
    /// <returns>This subscription.</returns>
    internal GroupBySubscription<TKey, T> Start(IObservable<T> source)
    {
        _source.Create(source.Subscribe(this));
        return this;
    }

    /// <summary>Releases the source after its last use.</summary>
    private void Release()
    {
        if (Interlocked.Decrement(ref _references) == 0)
        {
            _source.Dispose();
        }
    }

    /// <summary>Represents one live grouped sequence.</summary>
    /// <param name="key">The group key.</param>
    /// <param name="owner">The subscription that feeds the group.</param>
    /// <param name="elements">Distributes elements to the group subscribers.</param>
    private sealed class Group(
        TKey key,
        GroupBySubscription<TKey, T> owner,
        ReactiveUI.Primitives.Signals.Signal<T> elements) : RxLinq.IGroupedObservable<TKey, T>
    {
        /// <inheritdoc/>
        public TKey Key { get; } = key;

        /// <summary>Gets the signal that distributes elements to the group subscribers.</summary>
        internal ReactiveUI.Primitives.Signals.Signal<T> Elements { get; } = elements;

        /// <inheritdoc/>
        public IDisposable Subscribe(IObserver<T> observer)
        {
            _ = Interlocked.Increment(ref owner._references);
            return new MultipleDisposable(Elements.Subscribe(observer), Scope.Create(owner.Release));
        }
    }
}
