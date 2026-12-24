// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Latency;

/// <summary>Waits for a message that returns from the broker.</summary>
/// <param name="payload">The unique payload of the message.</param>
internal sealed class LatencyAnswer(byte[] payload)
{
    /// <summary>Supplies the time of the arrival.</summary>
    private readonly TaskCompletionSource<long> _arrival = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets a task that supplies the high-resolution time of the arrival.</summary>
    internal Task<long> Arrival => _arrival.Task;

    /// <summary>Completes the wait when a message has the expected payload.</summary>
    /// <param name="received">The received payload.</param>
    /// <param name="time">The high-resolution time of the arrival.</param>
    internal void Receive(byte[] received, long time)
    {
        if (received.AsSpan().SequenceEqual(payload))
        {
            _ = _arrival.TrySetResult(time);
        }
    }
}
