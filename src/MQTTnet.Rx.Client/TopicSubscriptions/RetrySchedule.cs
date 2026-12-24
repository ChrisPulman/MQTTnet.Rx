// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Controls when a failed operation runs again.</summary>
/// <param name="Policy">The delays between attempts.</param>
/// <param name="TimeProvider">The clock that measures the delays.</param>
[System.Diagnostics.DebuggerDisplay("RetrySchedule: {Policy}")]
internal sealed record RetrySchedule(MqttReconnectPolicy Policy, TimeProvider TimeProvider)
{
    /// <summary>The delay before the first retry in milliseconds.</summary>
    private const int InitialDelayMilliseconds = 200;

    /// <summary>The longest delay between retries in seconds.</summary>
    private const int MaximumDelaySeconds = 10;

    /// <summary>Gets the schedule used by topic pipelines.</summary>
    internal static RetrySchedule Default { get; } = new(
        MqttReconnectPolicy.Exponential(TimeSpan.FromMilliseconds(InitialDelayMilliseconds), TimeSpan.FromSeconds(MaximumDelaySeconds), 0),
        TimeProvider.System);

    /// <summary>Waits before the next attempt.</summary>
    /// <param name="failures">The one-based number of consecutive failures.</param>
    /// <param name="interruption">The task that ends the wait early.</param>
    /// <returns>A task that completes when the next attempt is due or the wait was interrupted.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal async Task WaitAsync(int failures, Task interruption) =>
        await interruption.WaitAsync(Policy.GetDelay(failures), TimeProvider).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
}
