// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Records requested delays and lets a test decide when each one elapses.</summary>
/// <param name="step">The time that passes between two readings of the clock.</param>
[System.Diagnostics.DebuggerDisplay("ManualTimeProvider: {Delays.Count} delays")]
public sealed class ManualTimeProvider(TimeSpan step) : TimeProvider
{
    /// <summary>The timers that have not elapsed.</summary>
    private readonly Queue<Action> _timers = new();

    /// <summary>The current timestamp.</summary>
    private long _timestamp;

    /// <summary>Gets the requested delays in request order.</summary>
    public IList<TimeSpan> Delays { get; } = [];

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Lets the oldest delay elapse and runs the code that waits for it on the calling thread.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Elapse() => _timers.Dequeue()();

    /// <inheritdoc/>
    public override long GetTimestamp()
    {
        _timestamp += step.Ticks;
        return _timestamp;
    }

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Delays.Add(dueTime);
        _timers.Enqueue(() => callback(state));
        return new ManualTimer();
    }

    /// <summary>Represents a timer that only the test elapses.</summary>
    private sealed class ManualTimer : ITimer
    {
        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Change(TimeSpan dueTime, TimeSpan period) => false;

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
