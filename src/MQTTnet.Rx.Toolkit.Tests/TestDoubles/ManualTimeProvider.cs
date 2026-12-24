// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>A clock that moves only when a test advances it.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    /// <summary>Protects the clock and its timers.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the active timers.</summary>
    private readonly List<ManualTimer> _timers = [];

    /// <summary>Stores the tests that wait for a timer.</summary>
    private readonly List<(TimeSpan DueTime, TaskCompletionSource Started)> _waiters = [];

    /// <summary>Stores the current time.</summary>
    private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, () => callback(state));
        _ = timer.Change(dueTime, period);
        return timer;
    }

    /// <inheritdoc/>
    public override long GetTimestamp() => GetUtcNow().Ticks;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    /// <summary>Moves the clock and runs every timer that becomes due.</summary>
    /// <param name="duration">The time to add.</param>
    internal void Advance(TimeSpan duration)
    {
        List<ManualTimer> due = [];
        lock (_gate)
        {
            _now += duration;
            for (var index = _timers.Count - 1; index >= 0; index--)
            {
                if (_timers[index].DueAt > _now)
                {
                    continue;
                }

                due.Add(_timers[index]);
                _timers.RemoveAt(index);
            }
        }

        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    /// <summary>Waits until the tested code has started a timer.</summary>
    /// <param name="dueTime">The delay of the timer.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>A task that completes when such a timer is active.</returns>
    internal async Task WaitForTimerAsync(TimeSpan dueTime, CancellationToken cancellationToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            foreach (var timer in _timers)
            {
                if (timer.DueTime == dueTime)
                {
                    return;
                }
            }

            _waiters.Add((dueTime, started));
        }

        await started.Task.WaitAsync(cancellationToken);
    }

    /// <summary>Starts, restarts or stops a timer.</summary>
    /// <param name="timer">The timer.</param>
    /// <param name="dueTime">The new delay.</param>
    private void Schedule(ManualTimer timer, TimeSpan dueTime)
    {
        lock (_gate)
        {
            _ = _timers.Remove(timer);
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                return;
            }

            timer.DueTime = dueTime;
            timer.DueAt = _now + dueTime;
            _timers.Add(timer);
            for (var index = _waiters.Count - 1; index >= 0; index--)
            {
                if (_waiters[index].DueTime != dueTime)
                {
                    continue;
                }

                _ = _waiters[index].Started.TrySetResult();
                _waiters.RemoveAt(index);
            }
        }
    }

    /// <summary>A timer that runs when its clock is advanced.</summary>
    /// <param name="clock">The clock.</param>
    /// <param name="fire">Runs the timer callback.</param>
    private sealed class ManualTimer(ManualTimeProvider clock, Action fire) : ITimer
    {
        /// <summary>Gets or sets when the timer is due.</summary>
        internal DateTimeOffset DueAt { get; set; }

        /// <summary>Gets or sets the requested delay.</summary>
        internal TimeSpan DueTime { get; set; }

        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            clock.Schedule(this, dueTime);
            return true;
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => clock.Schedule(this, Timeout.InfiniteTimeSpan);

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        /// <summary>Runs the timer callback.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Fire() => fire();
    }
}
