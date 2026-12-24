// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Moves observed events to the UI thread in short batches, so that heavy traffic does not block user input.</summary>
/// <param name="timeProvider">The clock that measures a batch.</param>
/// <param name="postToUi">Runs a callback on the UI thread.</param>
/// <param name="reportDropped">Receives the number of dropped events on the UI thread.</param>
internal sealed class UiEventQueue(TimeProvider timeProvider, Action<Action> postToUi, Action<long> reportDropped)
{
    /// <summary>Limits the number of waiting events that can be dropped.</summary>
    internal const int Capacity = 5_000;

    /// <summary>Limits how long one batch occupies the UI thread.</summary>
    private static readonly TimeSpan BatchDuration = TimeSpan.FromMilliseconds(15);

    /// <summary>Stores the waiting events.</summary>
    private readonly ConcurrentQueue<Action> _pending = [];

    /// <summary>Counts events dropped since the last report.</summary>
    private long _dropped;

    /// <summary>Tracks whether a batch has been requested.</summary>
    private int _scheduled;

    /// <summary>Runs a state change on the UI thread without waiting for queued events.</summary>
    /// <param name="action">The state change.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Post(Action action) => postToUi(action);

    /// <summary>Queues an event that must reach the UI.</summary>
    /// <param name="action">Applies the event.</param>
    internal void Enqueue(Action action)
    {
        _pending.Enqueue(action);
        Schedule();
    }

    /// <summary>Queues an event unless too many events are waiting.</summary>
    /// <param name="action">Applies the event.</param>
    internal void EnqueueOrDrop(Action action)
    {
        if (_pending.Count >= Capacity)
        {
            _ = Interlocked.Increment(ref _dropped);
            return;
        }

        Enqueue(action);
    }

    /// <summary>Applies queued events until the batch time is used up.</summary>
    private void Drain()
    {
        var start = timeProvider.GetTimestamp();
        while (_pending.TryDequeue(out var action))
        {
            action();
            if (timeProvider.GetElapsedTime(start) < BatchDuration)
            {
                continue;
            }

            postToUi(Drain);
            return;
        }

        Volatile.Write(ref _scheduled, 0);
        var dropped = Interlocked.Exchange(ref _dropped, 0);
        if (dropped != 0)
        {
            reportDropped(dropped);
        }

        // Another thread can queue an event after the last check and before the flag is cleared.
        if (_pending.IsEmpty)
        {
            return;
        }

        Schedule();
    }

    /// <summary>Requests a batch unless one is already requested.</summary>
    private void Schedule()
    {
        if (Interlocked.Exchange(ref _scheduled, 1) == 0)
        {
            postToUi(Drain);
        }
    }
}
