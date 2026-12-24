// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using TimerChannel = System.Threading.Channels.Channel;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Provides a clock that moves only when a test advances it, and reports every timer that is started.</summary>
internal sealed class SteppedTimeProvider : TimeProvider
{
    /// <summary>Serializes access to the clock and its timers.</summary>
    private readonly Lock _gate = new();

    /// <summary>Holds the timers that have not fired or been disposed.</summary>
    private readonly List<SteppedTimer> _timers = [];

    /// <summary>Reports the due time of every started timer.</summary>
    private readonly Channel<TimeSpan> _started = TimerChannel.CreateUnbounded<TimeSpan>();

    /// <summary>Holds the time that has passed.</summary>
    private TimeSpan _elapsed = TimeSpan.Zero;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Gets the number of timers that can still fire.</summary>
    internal int ActiveTimerCount
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count;
            }
        }
    }

    /// <inheritdoc/>
    public override long GetTimestamp()
    {
        lock (_gate)
        {
            return _elapsed.Ticks;
        }
    }

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch + TimeSpan.FromTicks(GetTimestamp());

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new SteppedTimer(this, callback, state);
        _ = timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>Waits for the next timer whose due time does not exceed a limit.</summary>
    /// <param name="longest">The longest due time to report.</param>
    /// <param name="timeout">The longest time to wait.</param>
    /// <returns>The due time of the timer.</returns>
    internal async Task<TimeSpan> NextTimerAsync(TimeSpan longest, TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        while (true)
        {
            var dueTime = await _started.Reader.ReadAsync(cancellation.Token).ConfigureAwait(false);
            if (dueTime <= longest)
            {
                return dueTime;
            }
        }
    }

    /// <summary>Moves the clock forward and fires every timer that becomes due.</summary>
    /// <param name="duration">The time to add.</param>
    internal void Advance(TimeSpan duration)
    {
        List<SteppedTimer> due;
        lock (_gate)
        {
            _elapsed += duration;
            due = _timers.FindAll(timer => timer.DueAt <= _elapsed);
            _ = _timers.RemoveAll(timer => timer.DueAt <= _elapsed);
        }

        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    /// <summary>Represents one timer that fires at most once.</summary>
    /// <param name="owner">The clock.</param>
    /// <param name="callback">The callback to run.</param>
    /// <param name="state">The callback state.</param>
    private sealed class SteppedTimer(SteppedTimeProvider owner, TimerCallback callback, object? state) : ITimer
    {
        /// <summary>Gets the time at which the timer fires.</summary>
        public TimeSpan DueAt { get; private set; }

        /// <summary>Runs the callback.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Fire() => callback(state);

        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (owner._gate)
            {
                _ = owner._timers.Remove(this);
                if (dueTime == Timeout.InfiniteTimeSpan)
                {
                    return true;
                }

                DueAt = owner._elapsed + dueTime;
                owner._timers.Add(this);
            }

            _ = owner._started.Writer.TryWrite(dueTime);
            return true;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            lock (owner._gate)
            {
                _ = owner._timers.Remove(this);
            }
        }

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
