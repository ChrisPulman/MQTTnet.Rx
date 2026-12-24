// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Provides a clock and timers that only move when a test advances them.</summary>
/// <param name="start">The first time.</param>
internal sealed class ServerTimeProvider(DateTimeOffset start) : TimeProvider
{
    /// <summary>Holds the active timers.</summary>
    private readonly ConcurrentDictionary<ManualTimer, bool> _timers = [];

    /// <summary>The ticks that passed since the start.</summary>
    private long _elapsedTicks;

    /// <summary>Gets the number of active timers.</summary>
    internal int TimerCount => _timers.Count;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, () => callback(state));
        _ = timer.Change(dueTime, period);
        return timer;
    }

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => start.AddTicks(Interlocked.Read(ref _elapsedTicks));

    /// <summary>Moves the clock and lets every timer elapse once.</summary>
    /// <param name="time">The time to add.</param>
    internal void Advance(TimeSpan time)
    {
        _ = Interlocked.Add(ref _elapsedTicks, time.Ticks);
        foreach (var (timer, _) in _timers)
        {
            timer.Elapse();
        }
    }

    /// <summary>Represents a timer that elapses when the clock moves.</summary>
    /// <param name="owner">The clock.</param>
    /// <param name="elapse">Runs the timer callback.</param>
    private sealed class ManualTimer(ServerTimeProvider owner, Action elapse) : ITimer
    {
        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                Dispose();
                return true;
            }

            _ = owner._timers.TryAdd(this, true);
            return true;
        }

        /// <inheritdoc/>
        public void Dispose() => _ = owner._timers.TryRemove(this, out _);

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        /// <summary>Runs the timer callback.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Elapse() => elapse();
    }
}
