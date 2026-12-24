// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the pace at which a failing pipeline is resubscribed.</summary>
public sealed class PipelineRetryTests
{
    /// <summary>The subscriptions that a permanent failure causes without a delay.</summary>
    private const int ImmediateSubscriptionCount = 2;

    /// <summary>The number of delayed retries to observe.</summary>
    private const int DelayedRetryCount = 12;

    /// <summary>The failure of the sources.</summary>
    private const string FailureMessage = "The source failed.";

    /// <summary>The value emitted by the sources.</summary>
    private const int Value = 7;

    /// <summary>The time after which earlier failures no longer count.</summary>
    private static readonly TimeSpan HealthyTime = TimeSpan.FromSeconds(11);

    /// <summary>The longest delay between retries.</summary>
    private static readonly TimeSpan MaximumDelay = TimeSpan.FromSeconds(5);

    /// <summary>The longest time to wait for a timer.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a permanent failure is retried once at once and then at growing intervals.</summary>
    /// <param name="throws">Whether the source throws instead of reporting an error.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PermanentFailureIsRetriedAtGrowingIntervalsAsync(bool throws)
    {
        var clock = new SteppedTimeProvider();
        var source = new ScriptedObservable<int>((_, observer) =>
        {
            var failure = new InvalidOperationException(FailureMessage);
            if (throws)
            {
                throw failure;
            }

            observer.OnNext(Value);
            observer.OnError(failure);
            return Scope.Empty;
        });

        using var subscription = PrimitivesObservableCompatibilityExtensions.Retry(source, clock).Subscribe(static _ => { });
        await Assert.That(source.SubscribeCount).IsEqualTo(ImmediateSubscriptionCount);

        var delays = new List<TimeSpan>();
        for (var retry = 0; retry < DelayedRetryCount; retry++)
        {
            var delay = await clock.NextTimerAsync(MaximumDelay, OperationTimeout);
            delays.Add(delay);
            clock.Advance(delay);
        }

        await Assert.That(source.SubscribeCount).IsEqualTo(ImmediateSubscriptionCount + DelayedRetryCount);
        await Assert.That(delays[0]).IsLessThan(TimeSpan.FromSeconds(1));
        await Assert.That(delays[^1]).IsGreaterThan(TimeSpan.FromSeconds(1));
        await Assert.That(delays.TrueForAll(static delay => delay <= MaximumDelay)).IsTrue();
    }

    /// <summary>Verifies that a failure after a healthy period is retried at once.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task FailureAfterAHealthyPeriodIsRetriedAtOnceAsync()
    {
        var clock = new SteppedTimeProvider();
        IObserver<int>? current = null;
        var source = new ScriptedObservable<int>((_, observer) =>
        {
            current = observer;
            return Scope.Empty;
        });
        var failure = new InvalidOperationException(FailureMessage);

        using var subscription = PrimitivesObservableCompatibilityExtensions.Retry(source, clock).Subscribe(static _ => { });
        current!.OnError(failure);
        clock.Advance(TimeSpan.FromMinutes(1));
        current!.OnError(failure);

        await Assert.That(source.SubscribeCount).IsEqualTo(ImmediateSubscriptionCount + 1);
        await Assert.That(clock.ActiveTimerCount).IsZero();
    }

    /// <summary>Verifies that disposal cancels a delayed retry.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task DisposalCancelsADelayedRetryAsync()
    {
        var clock = new SteppedTimeProvider();
        var source = new ScriptedObservable<int>(static (_, observer) =>
        {
            observer.OnError(new InvalidOperationException(FailureMessage));
            return Scope.Empty;
        });

        var subscription = PrimitivesObservableCompatibilityExtensions.Retry(source, clock).Subscribe(static _ => { });
        await Assert.That(clock.ActiveTimerCount).IsEqualTo(1);
        subscription.Dispose();
        clock.Advance(OperationTimeout);

        await Assert.That(clock.ActiveTimerCount).IsZero();
        await Assert.That(source.SubscribeCount).IsEqualTo(ImmediateSubscriptionCount);
    }

    /// <summary>Verifies that a source that fails after the disposal is not subscribed again.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task DisposalDuringASubscriptionStopsTheRetryAsync()
    {
        var clock = new SteppedTimeProvider();
        IDisposable? subscription = null;
        IObserver<int>? current = null;
        var source = new ScriptedObservable<int>((_, observer) =>
        {
            if (current is null)
            {
                current = observer;
                return Scope.Empty;
            }

            subscription!.Dispose();
            clock.Advance(HealthyTime);
            observer.OnError(new InvalidOperationException(FailureMessage));
            return Scope.Empty;
        });
        subscription = PrimitivesObservableCompatibilityExtensions.Retry(source, clock).Subscribe(static _ => { });

        current!.OnError(new InvalidOperationException(FailureMessage));

        await Assert.That(source.SubscribeCount).IsEqualTo(ImmediateSubscriptionCount);
        await Assert.That(clock.ActiveTimerCount).IsZero();
    }
}
