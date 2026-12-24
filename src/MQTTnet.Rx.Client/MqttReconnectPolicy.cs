// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Controls when a client retries a lost or refused connection.</summary>
/// <param name="InitialDelay">The delay before the first retry.</param>
/// <param name="MaximumDelay">The longest delay between retries.</param>
/// <param name="Multiplier">The factor applied to the delay after each failed attempt.</param>
/// <param name="JitterFactor">The largest random share of the delay that is subtracted, from 0 to 1.</param>
/// <param name="MaxAttempts">The number of consecutive failures to accept, or 0 for no limit.</param>
[System.Diagnostics.DebuggerDisplay("MqttReconnectPolicy: {InitialDelay} to {MaximumDelay}")]
public sealed record MqttReconnectPolicy(
    TimeSpan InitialDelay,
    TimeSpan MaximumDelay,
    double Multiplier,
    double JitterFactor,
    int MaxAttempts)
{
    /// <summary>The factor used by <see cref="Exponential"/>.</summary>
    private const double ExponentialMultiplier = 2;

    /// <summary>The random share used by <see cref="Exponential"/>.</summary>
    private const double ExponentialJitter = 0.2;

    /// <summary>The number of steps in a random jitter sample.</summary>
    private const int JitterResolution = 1_000_000;

    /// <summary>Gets the decision to retry a failure, or <see langword="null"/> to retry every failure.</summary>
    public Func<MqttReconnectContext, bool>? ShouldRetry { get; init; }

    /// <summary>Creates a policy that always waits the same time.</summary>
    /// <param name="delay">The delay between attempts.</param>
    /// <param name="maxAttempts">The number of consecutive failures to accept, or 0 for no limit.</param>
    /// <returns>The policy.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static MqttReconnectPolicy Fixed(TimeSpan delay, int maxAttempts) => new(delay, delay, 1, 0, maxAttempts);

    /// <summary>Creates a policy that doubles its delay with jitter and stops after a permanent refusal.</summary>
    /// <param name="initialDelay">The delay before the first retry.</param>
    /// <param name="maximumDelay">The longest delay between retries.</param>
    /// <param name="maxAttempts">The number of consecutive failures to accept, or 0 for no limit.</param>
    /// <returns>The policy.</returns>
    public static MqttReconnectPolicy Exponential(TimeSpan initialDelay, TimeSpan maximumDelay, int maxAttempts) =>
        new(initialDelay, maximumDelay, ExponentialMultiplier, ExponentialJitter, maxAttempts) { ShouldRetry = static context => !context.IsPermanentFailure };

    /// <summary>Gets the delay before the next attempt.</summary>
    /// <param name="attempt">The one-based number of consecutive failed attempts.</param>
    /// <returns>The delay, including jitter.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="attempt"/> is less than one.</exception>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public TimeSpan GetDelay(int attempt) =>
        GetDelay(attempt, RandomNumberGenerator.GetInt32(JitterResolution) / (double)JitterResolution);

    /// <summary>Determines whether another attempt is allowed.</summary>
    /// <param name="context">The failed attempt.</param>
    /// <returns><see langword="true"/> when the client should try again.</returns>
    public bool AllowsRetry(MqttReconnectContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return (MaxAttempts == 0 || context.Attempt < MaxAttempts) && (ShouldRetry is null || ShouldRetry(context));
    }

    /// <summary>Gets the delay before the next attempt for a known random sample.</summary>
    /// <param name="attempt">The one-based number of consecutive failed attempts.</param>
    /// <param name="sample">The random sample, from 0 to 1.</param>
    /// <returns>The delay, including jitter.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="attempt"/> is less than one.</exception>
    internal TimeSpan GetDelay(int attempt, double sample)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);

        // An infinite factor would turn a zero initial delay into NaN.
        var factor = Math.Min(Math.Pow(Multiplier, attempt - 1), double.MaxValue);
        var delay = Math.Min(InitialDelay.TotalMilliseconds * factor, MaximumDelay.TotalMilliseconds);
        return TimeSpan.FromMilliseconds(delay * (1 - (JitterFactor * sample)));
    }
}
