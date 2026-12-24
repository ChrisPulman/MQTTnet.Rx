// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Enforces the MQTT 5 expiry intervals that MQTTnet stores but does not apply.</summary>
public static class MqttServerExpiryExtensions
{
    /// <summary>Provides expiry for an MQTT server.</summary>
    /// <param name="server">The server.</param>
    extension(MqttServer server)
    {
        /// <summary>Removes expired sessions and expired retained messages while the sequence is subscribed.</summary>
        /// <param name="scanInterval">The time between two scans, which is the greatest delay of a removal.</param>
        /// <returns>A cold sequence that emits every removed session and message.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scanInterval"/> is not positive.</exception>
        /// <remarks>
        /// The interval of a retained message that was stored before the subscription starts at the first scan. Subscribe
        /// in <see cref="MqttServerLifetimeOptions.ConfigureBeforeStart"/> to measure every message from its arrival.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttExpiryEvent> EnforceExpiry(TimeSpan scanInterval) =>
            server.EnforceExpiry(scanInterval, TimeProvider.System);

        /// <summary>Removes expired sessions and expired retained messages while the sequence is subscribed.</summary>
        /// <param name="scanInterval">The time between two scans, which is the greatest delay of a removal.</param>
        /// <param name="timeProvider">Provides the time and the timer.</param>
        /// <returns>A cold sequence that emits every removed session and message.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scanInterval"/> is not positive.</exception>
        /// <remarks>
        /// The interval of a retained message that was stored before the subscription starts at the first scan. Subscribe
        /// in <see cref="MqttServerLifetimeOptions.ConfigureBeforeStart"/> to measure every message from its arrival.
        /// </remarks>
        public IObservable<MqttExpiryEvent> EnforceExpiry(TimeSpan scanInterval, TimeProvider timeProvider)
        {
            Validate(server, scanInterval, timeProvider);
            return ServerTracking.Track(() => new ExpiryEnforcer(server, scanInterval, timeProvider));
        }

        /// <summary>Removes expired sessions and expired retained messages while the sequence is subscribed.</summary>
        /// <param name="scanInterval">The time between two scans, which is the greatest delay of a removal.</param>
        /// <returns>A cold asynchronous sequence that emits every removed session and message.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scanInterval"/> is not positive.</exception>
        /// <remarks>
        /// The interval of a retained message that was stored before the subscription starts at the first scan.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttExpiryEvent> ObserveEnforceExpiry(TimeSpan scanInterval) =>
            server.ObserveEnforceExpiry(scanInterval, TimeProvider.System);

        /// <summary>Removes expired sessions and expired retained messages while the sequence is subscribed.</summary>
        /// <param name="scanInterval">The time between two scans, which is the greatest delay of a removal.</param>
        /// <param name="timeProvider">Provides the time and the timer.</param>
        /// <returns>A cold asynchronous sequence that emits every removed session and message.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scanInterval"/> is not positive.</exception>
        /// <remarks>
        /// The interval of a retained message that was stored before the subscription starts at the first scan.
        /// </remarks>
        public IObservableAsync<MqttExpiryEvent> ObserveEnforceExpiry(TimeSpan scanInterval, TimeProvider timeProvider)
        {
            Validate(server, scanInterval, timeProvider);
            return ServerTracking.TrackAsync(() => new ExpiryEnforcer(server, scanInterval, timeProvider));
        }
    }

    /// <summary>Checks the arguments of an expiry sequence.</summary>
    /// <param name="server">The server.</param>
    /// <param name="scanInterval">The time between two scans.</param>
    /// <param name="timeProvider">Provides the time and the timer.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scanInterval"/> is not positive.</exception>
    private static void Validate(MqttServer server, TimeSpan scanInterval, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(scanInterval, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(timeProvider);
    }
}
