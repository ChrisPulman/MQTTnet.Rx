// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Provides a clock that moves only when a test advances it.</summary>
internal sealed class SubscriptionTestTimeProvider : TimeProvider
{
    /// <summary>The longest time a test waits for a timer.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>Guards the clock and its timers.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the active timers.</summary>
    private readonly List<ManualTimer> _timers = [];

    /// <summary>Stores the tests that wait for a timer.</summary>
    private readonly List<(TimeSpan DueTime, TaskCompletionSource Signal)> _waiters = [];

    /// <summary>The current time.</summary>
    private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

    /// <summary>Gets the number of active timers.</summary>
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
    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state, period);
        lock (_gate)
        {
            timer.DueTime = dueTime;
            timer.DueAt = _now + dueTime;
            _timers.Add(timer);
            foreach (var waiter in _waiters)
            {
                if (waiter.DueTime == dueTime)
                {
                    _ = waiter.Signal.TrySetResult();
                }
            }
        }

        return timer;
    }

    /// <summary>Waits until a timer with a due time is active.</summary>
    /// <param name="dueTime">The due time.</param>
    /// <returns>A task that completes with the timer.</returns>
    internal Task WaitForTimerAsync(TimeSpan dueTime)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_timers.Exists(timer => timer.DueTime == dueTime))
            {
                return Task.CompletedTask;
            }

            _waiters.Add((dueTime, signal));
        }

        return signal.Task.WaitAsync(WaitLimit);
    }

    /// <summary>Moves the clock and runs the timers that become due.</summary>
    /// <param name="duration">The time to move by.</param>
    internal void Advance(TimeSpan duration)
    {
        ManualTimer[] due;
        lock (_gate)
        {
            _now += duration;
            due = [.. _timers.FindAll(timer => timer.DueAt <= _now)];
            foreach (var timer in due)
            {
                if (timer.Period > TimeSpan.Zero)
                {
                    timer.DueAt = _now + timer.Period;
                }
                else
                {
                    _ = _timers.Remove(timer);
                }
            }
        }

        foreach (var timer in due)
        {
            timer.Run();
        }
    }

    /// <summary>Forgets a timer.</summary>
    /// <param name="timer">The timer.</param>
    private void Remove(ManualTimer timer)
    {
        lock (_gate)
        {
            _ = _timers.Remove(timer);
        }
    }

    /// <summary>Represents one timer of the clock.</summary>
    /// <param name="owner">The clock.</param>
    /// <param name="callback">The timer callback.</param>
    /// <param name="state">The callback state.</param>
    /// <param name="period">The time between two runs, or a value that is not positive for one run.</param>
    private sealed class ManualTimer(SubscriptionTestTimeProvider owner, TimerCallback callback, object? state, TimeSpan period) : ITimer
    {
        /// <summary>Gets the time between two runs.</summary>
        internal TimeSpan Period { get; } = period;

        /// <summary>Gets or sets the requested due time.</summary>
        internal TimeSpan DueTime { get; set; }

        /// <summary>Gets or sets the time of the next run.</summary>
        internal DateTimeOffset DueAt { get; set; }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Change(TimeSpan dueTime, TimeSpan period) => false;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => owner.Remove(this);

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        /// <summary>Runs the callback.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Run() => callback(state);
    }
}
