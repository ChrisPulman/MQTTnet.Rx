// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Creates sequences that own a broker tracker.</summary>
internal static class ServerTracking
{
    /// <summary>Creates a tracker for every subscription.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="createTracker">Creates the tracker.</param>
    /// <returns>A cold sequence of the tracker values.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<T> Track<T>(Func<IServerTracker<T>> createTracker) =>
        SignalFactory.Create<T>(observer =>
        {
            var tracker = createTracker();
            var reading = SignalFactory.FromAsyncEnumerable(new RepeatedReads<T>(tracker.ReadAsync)).Subscribe(observer);
            return new MultipleDisposable(reading, tracker);
        });

    /// <summary>Creates a tracker for every asynchronous subscription.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="createTracker">Creates the tracker.</param>
    /// <returns>A cold asynchronous sequence of the tracker values.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservableAsync<T> TrackAsync<T>(Func<IServerTracker<T>> createTracker) =>
        SignalAsync.Create<T>(async (observer, cancellationToken) =>
        {
            var tracker = createTracker();
            var reading = await SignalAsync.FromAsyncEnumerable(new RepeatedReads<T>(tracker.ReadAsync))
                .SubscribeAsync(observer, cancellationToken)
                .ConfigureAwait(false);
            return DisposableAsync.Create(
                (reading, tracker),
                static async state =>
                {
                    // The reader stops first, because a disposed tracker does not wait any longer.
                    await state.reading.DisposeAsync().ConfigureAwait(false);
                    state.tracker.Dispose();
                });
        });
}
