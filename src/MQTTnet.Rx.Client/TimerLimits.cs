// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Adapts configured durations to the range that timers accept.</summary>
internal static class TimerLimits
{
    /// <summary>The longest duration that every timer accepts, which is about 24 days.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromMilliseconds(int.MaxValue);

    /// <summary>Limits a duration to the supported range.</summary>
    /// <param name="duration">The duration.</param>
    /// <returns>The duration, or the nearest supported one. An infinite duration stays infinite.</returns>
    internal static TimeSpan Limit(TimeSpan duration)
    {
        if (duration > Longest)
        {
            return Longest;
        }

        return duration < TimeSpan.Zero && duration != Timeout.InfiniteTimeSpan ? TimeSpan.Zero : duration;
    }
}
