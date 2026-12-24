// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Waits for a state that other threads produce.</summary>
internal static class Polling
{
    /// <summary>The time between two checks.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(10);

    /// <summary>Checks a condition until it is true. The checks run on the calling synchronization context.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>A task that completes when the condition is true.</returns>
    internal static async Task WaitUntilAsync(Func<Task<bool>> condition, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (!await condition())
        {
            _ = await timer.WaitForNextTickAsync(cancellationToken);
        }
    }
}
