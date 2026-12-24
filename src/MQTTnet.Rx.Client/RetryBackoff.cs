// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Spaces the retries of one pipeline: the first retry is immediate and later ones wait longer.</summary>
/// <param name="timeProvider">The time source.</param>
internal sealed class RetryBackoff(TimeProvider timeProvider)
{
    /// <summary>The delay before the second consecutive retry, in milliseconds.</summary>
    private const int InitialDelayMilliseconds = 100;

    /// <summary>The longest delay between retries, in seconds.</summary>
    private const int MaximumDelaySeconds = 5;

    /// <summary>The time without a failure after which a pipeline counts as healthy, in seconds.</summary>
    private const int HealthyAfterSeconds = 2 * MaximumDelaySeconds;

    /// <summary>The delays between consecutive retries.</summary>
    private static readonly MqttReconnectPolicy Policy = MqttReconnectPolicy.Exponential(
        TimeSpan.FromMilliseconds(InitialDelayMilliseconds),
        TimeSpan.FromSeconds(MaximumDelaySeconds),
        0);

    /// <summary>The number of consecutive failures.</summary>
    private int _failures;

    /// <summary>The time of the last failure.</summary>
    private long _lastFailure;

    /// <summary>Records a failure and gets the delay before the next attempt.</summary>
    /// <returns>The delay, or <see cref="TimeSpan.Zero"/> to retry at once.</returns>
    internal TimeSpan NextDelay()
    {
        var now = timeProvider.GetTimestamp();
        if (timeProvider.GetElapsedTime(_lastFailure, now).TotalSeconds > HealthyAfterSeconds)
        {
            _failures = 0;
        }

        _lastFailure = now;
        _failures++;
        return _failures == 1 ? TimeSpan.Zero : Policy.GetDelay(_failures - 1);
    }

    /// <summary>Records a success, so that the next failure counts as the first one.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Reset() => _failures = 0;
}
