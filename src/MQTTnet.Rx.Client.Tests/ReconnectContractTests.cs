// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the reconnect policy, its context and the refusal exception.</summary>
public sealed class ReconnectContractTests
{
    /// <summary>The number of failures accepted by limited policies.</summary>
    private const int MaxAttempts = 3;

    /// <summary>An attempt whose exponential factor exceeds the range of a double.</summary>
    private const int EndlessAttempt = 5_000;

    /// <summary>The text of a test exception.</summary>
    private const string Message = "refused";

    /// <summary>The delay before the first retry.</summary>
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(1);

    /// <summary>The longest delay.</summary>
    private static readonly TimeSpan MaximumDelay = TimeSpan.FromSeconds(5);

    /// <summary>Verifies that a fixed policy never changes its delay.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task FixedDelayStaysTheSameAsync()
    {
        var policy = MqttReconnectPolicy.Fixed(InitialDelay, 0);

        await Assert.That(policy.GetDelay(1)).IsEqualTo(InitialDelay);
        await Assert.That(policy.GetDelay(EndlessAttempt)).IsEqualTo(InitialDelay);
        await Assert.That(policy.AllowsRetry(CreateContext(EndlessAttempt, MqttClientConnectResultCode.Banned))).IsTrue();
    }

    /// <summary>Verifies the growth, the limit and the jitter of an exponential policy.</summary>
    /// <param name="attempt">The failed attempt.</param>
    /// <param name="sample">The random sample.</param>
    /// <param name="expectedSeconds">The expected delay.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(1, 0, 1)]
    [Arguments(2, 0, 2)]
    [Arguments(3, 0, 4)]
    [Arguments(4, 0, 5)]
    [Arguments(EndlessAttempt, 0, 5)]
    [Arguments(4, 1, 4)]
    public async Task ExponentialDelayGrowsToTheMaximumAsync(int attempt, double sample, double expectedSeconds)
    {
        var policy = MqttReconnectPolicy.Exponential(InitialDelay, MaximumDelay, 0);

        await Assert.That(policy.GetDelay(attempt, sample)).IsEqualTo(TimeSpan.FromSeconds(expectedSeconds));
    }

    /// <summary>Verifies that a policy without an initial delay works for any number of attempts.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ZeroInitialDelayStaysZeroAsync()
    {
        var policy = MqttReconnectPolicy.Exponential(TimeSpan.Zero, MaximumDelay, 0);

        await Assert.That(policy.GetDelay(EndlessAttempt)).IsEqualTo(TimeSpan.Zero);
    }

    /// <summary>Verifies that random delays stay within their limits.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RandomDelayStaysWithinTheJitterAsync()
    {
        const double SmallestShare = 0.8;
        var delay = MqttReconnectPolicy.Exponential(InitialDelay, MaximumDelay, 0).GetDelay(1);

        await Assert.That(delay).IsGreaterThanOrEqualTo(InitialDelay * SmallestShare);
        await Assert.That(delay).IsLessThanOrEqualTo(InitialDelay);
    }

    /// <summary>Verifies when a policy allows another attempt.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RetryEndsAtTheLimitAndAtPermanentFailuresAsync()
    {
        var policy = MqttReconnectPolicy.Exponential(InitialDelay, MaximumDelay, MaxAttempts);

        await Assert.That(policy.AllowsRetry(CreateContext(MaxAttempts - 1, null))).IsTrue();
        await Assert.That(policy.AllowsRetry(CreateContext(MaxAttempts, null))).IsFalse();
        await Assert.That(policy.AllowsRetry(CreateContext(1, MqttClientConnectResultCode.ServerBusy))).IsTrue();
        await Assert.That(policy.AllowsRetry(CreateContext(1, MqttClientConnectResultCode.NotAuthorized))).IsFalse();
        await Assert.That(() => policy.AllowsRetry(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => policy.GetDelay(0)).Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>Verifies which refusals cannot be solved by another attempt.</summary>
    /// <param name="resultCode">The answer of the broker.</param>
    /// <param name="isPermanent">Whether the refusal is permanent.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(null, false)]
    [Arguments(MqttClientConnectResultCode.Success, false)]
    [Arguments(MqttClientConnectResultCode.UnspecifiedError, false)]
    [Arguments(MqttClientConnectResultCode.ServerUnavailable, false)]
    [Arguments(MqttClientConnectResultCode.QuotaExceeded, false)]
    [Arguments(MqttClientConnectResultCode.UseAnotherServer, false)]
    [Arguments(MqttClientConnectResultCode.MalformedPacket, true)]
    [Arguments(MqttClientConnectResultCode.ProtocolError, true)]
    [Arguments(MqttClientConnectResultCode.UnsupportedProtocolVersion, true)]
    [Arguments(MqttClientConnectResultCode.ClientIdentifierNotValid, true)]
    [Arguments(MqttClientConnectResultCode.BadUserNameOrPassword, true)]
    [Arguments(MqttClientConnectResultCode.NotAuthorized, true)]
    [Arguments(MqttClientConnectResultCode.Banned, true)]
    [Arguments(MqttClientConnectResultCode.BadAuthenticationMethod, true)]
    public async Task PermanentFailuresAreRecognizedAsync(MqttClientConnectResultCode? resultCode, bool isPermanent)
    {
        var context = CreateContext(1, resultCode);

        await Assert.That(context.IsPermanentFailure).IsEqualTo(isPermanent);
        await Assert.That(context.Exception).IsNotNull();
    }

    /// <summary>Verifies every way to create the refusal exception.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RejectionDescribesTheAnswerAsync()
    {
        var cause = new InvalidOperationException(Message);
        var result = new MqttClientConnectResult { ResultCode = MqttClientConnectResultCode.Banned };
        var described = new MqttClientConnectResult { ResultCode = MqttClientConnectResultCode.Banned, ReasonString = Message };

        await Assert.That(new MqttClientConnectRejectedException().ConnectResult).IsNull();
        await Assert.That(new MqttClientConnectRejectedException(Message).Message).IsEqualTo(Message);
        await Assert.That(new MqttClientConnectRejectedException(Message, cause).InnerException).IsSameReferenceAs(cause);
        await Assert.That(new MqttClientConnectRejectedException(result).ConnectResult).IsSameReferenceAs(result);
        await Assert.That(new MqttClientConnectRejectedException(result).Message).IsEqualTo("The broker refused the connection: Banned.");
        await Assert.That(new MqttClientConnectRejectedException(described).Message).IsEqualTo("The broker refused the connection: Banned (refused).");
        await Assert.That(static () => new MqttClientConnectRejectedException((MqttClientConnectResult)null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Creates the description of a failed attempt.</summary>
    /// <param name="attempt">The number of the attempt.</param>
    /// <param name="resultCode">The answer of the broker.</param>
    /// <returns>The description.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttReconnectContext CreateContext(int attempt, MqttClientConnectResultCode? resultCode) =>
        new(attempt, new InvalidOperationException(Message), resultCode);
}
