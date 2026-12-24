// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Gives a message the same arrival time in every topic hub of a client.</summary>
/// <remarks>The client delivers one message at a time, so only the latest message is remembered. The caller holds the lock of the hubs.</remarks>
internal sealed class MessageArrivalClock
{
    /// <summary>The latest message, which this clock does not keep alive.</summary>
    private readonly WeakReference<MqttApplicationMessageReceivedEventArgs?> _message = new(null);

    /// <summary>The time at which the latest message arrived.</summary>
    private long _time;

    /// <summary>Gets the time at which the first hub received a message.</summary>
    /// <param name="message">The received message.</param>
    /// <returns>The <see cref="Stopwatch"/> timestamp.</returns>
    internal long GetArrivalTime(MqttApplicationMessageReceivedEventArgs message)
    {
        if (!_message.TryGetTarget(out var latest) || !ReferenceEquals(latest, message))
        {
            _message.SetTarget(message);
            _time = Stopwatch.GetTimestamp();
        }

        return _time;
    }
}
