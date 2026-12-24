// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Provides a fixed time and timers that record their delay and then expire at once.</summary>
internal sealed class RecordingTimeProvider : TimeProvider
{
    /// <summary>The requested delays.</summary>
    private readonly ConcurrentQueue<TimeSpan> _delays = new();

    /// <summary>Indicates whether the next timer fails.</summary>
    private bool _failsNextTimer;

    /// <summary>Gets or sets the current time.</summary>
    internal DateTimeOffset UtcNow { get; set; } = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => UtcNow;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _delays.Enqueue(dueTime);
        if (Interlocked.Exchange(ref _failsNextTimer, false))
        {
            throw new InvalidOperationException("scripted timer failure");
        }

        return System.CreateTimer(callback, state, TimeSpan.Zero, period);
    }

    /// <summary>Lets the next timer fail.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void FailNextTimer() => Volatile.Write(ref _failsNextTimer, true);

    /// <summary>Gets the requested delays.</summary>
    /// <returns>The delays in request order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal string GetDelays() => string.Join(',', _delays);
}
