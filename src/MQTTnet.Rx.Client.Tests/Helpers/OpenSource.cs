// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Emits one value to every observer, stays open and counts its subscriptions.</summary>
/// <typeparam name="T">The emitted value type.</typeparam>
/// <param name="value">The value to emit.</param>
internal sealed class OpenSource<T>(T value) : IObservable<T>
{
    /// <summary>The number of subscriptions made so far.</summary>
    private int _subscribeCount;

    /// <summary>The number of subscriptions that were not disposed.</summary>
    private int _activeCount;

    /// <summary>Gets the number of subscriptions made so far.</summary>
    internal int SubscribeCount => Volatile.Read(ref _subscribeCount);

    /// <summary>Gets the number of subscriptions that were not disposed.</summary>
    internal int ActiveCount => Volatile.Read(ref _activeCount);

    /// <inheritdoc/>
    IDisposable IObservable<T>.Subscribe(IObserver<T> observer)
    {
        _ = Interlocked.Increment(ref _subscribeCount);
        _ = Interlocked.Increment(ref _activeCount);
        observer.OnNext(value);
        return new Lifetime(this);
    }

    /// <summary>Counts one active subscription.</summary>
    /// <param name="owner">The subscribed source.</param>
    private sealed class Lifetime(OpenSource<T> owner) : IDisposable
    {
        /// <summary>Tracks whether the subscription was disposed.</summary>
        private int _disposed;

        /// <inheritdoc/>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _ = Interlocked.Decrement(ref owner._activeCount);
            }
        }
    }
}
