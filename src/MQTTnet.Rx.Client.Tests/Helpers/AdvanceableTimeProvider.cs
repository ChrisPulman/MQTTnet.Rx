// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Provides a clock that only moves when a test advances it.</summary>
internal sealed class AdvanceableTimeProvider : TimeProvider, IDisposable
{
    /// <summary>Guards the clock and its timers.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the active timers.</summary>
    private readonly List<ManualTimer> _timers = [];

    /// <summary>Signals each timer that is started.</summary>
    private readonly SemaphoreSlim _started = new(0);

    /// <summary>The current time.</summary>
    private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override long GetTimestamp() => GetUtcNow().Ticks;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, () => callback(state));
        _ = timer.Change(dueTime, period);
        return timer;
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _started.Dispose();

    /// <summary>Waits until the code under test has started another timer.</summary>
    /// <param name="timeout">The longest wait.</param>
    /// <returns>The task that completes when a timer has been started since the previous call.</returns>
    /// <exception cref="TimeoutException">No timer was started in time.</exception>
    internal async Task WaitForTimerAsync(TimeSpan timeout)
    {
        if (!await _started.WaitAsync(timeout).ConfigureAwait(false))
        {
            throw new TimeoutException("No timer was started.");
        }
    }

    /// <summary>Moves the clock and runs the timers that become due.</summary>
    /// <param name="duration">The time to add.</param>
    internal void Advance(TimeSpan duration)
    {
        List<ManualTimer> due;
        lock (_gate)
        {
            _now += duration;
            due = _timers.FindAll(timer => timer.DueAt <= _now);
            _ = _timers.RemoveAll(due.Contains);
        }

        foreach (var timer in due)
        {
            timer.Run();
        }
    }

    /// <summary>Represents a timer that runs once when the clock reaches its due time.</summary>
    /// <param name="clock">The owning clock.</param>
    /// <param name="callback">The action to run.</param>
    private sealed class ManualTimer(AdvanceableTimeProvider clock, Action callback) : ITimer
    {
        /// <summary>Gets the time at which the timer runs.</summary>
        internal DateTimeOffset DueAt { get; private set; }

        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock._gate)
            {
                _ = clock._timers.Remove(this);
                if (dueTime == Timeout.InfiniteTimeSpan)
                {
                    return true;
                }

                DueAt = clock._now + dueTime;
                clock._timers.Add(this);
            }

            _ = clock._started.Release();
            return true;
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => _ = Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        /// <summary>Runs the timer callback.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Run() => callback();
    }
}
