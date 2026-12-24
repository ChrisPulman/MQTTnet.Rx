// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the operator that subscribes again after an error.</summary>
public sealed class RetryOperatorTests
{
    /// <summary>The subscription that delivers a value.</summary>
    private const int LastAttempt = 3;

    /// <summary>Verifies that errors are retried and that nothing follows the completion.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RetrySubscribesUntilCompletionAsync()
    {
        var source = new ScriptedObservable<int>(static (attempt, observer) =>
        {
            if (attempt == 1)
            {
                throw new InvalidOperationException("subscribe");
            }

            if (attempt == LastAttempt)
            {
                observer.OnNext(attempt);
                observer.OnCompleted();
                observer.OnNext(0);
                observer.OnCompleted();
            }
            else
            {
                observer.OnError(new InvalidOperationException("source"));
            }

            return EmptyDisposable.Instance;
        });
        var recorder = new TopicStreamRecorder<int>();
        using var subscription = PrimitivesObservableCompatibilityExtensions.Retry(source).Subscribe(recorder);

        await recorder.WaitForCompletionAsync();

        await Assert.That(recorder.Values).IsEquivalentTo([LastAttempt]);
        await Assert.That(source.SubscribeCount).IsEqualTo(LastAttempt);
    }

    /// <summary>Verifies that a disposed subscription does not subscribe again.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DisposedRetryIgnoresErrorsAsync()
    {
        IObserver<int>? current = null;
        var source = new ScriptedObservable<int>((_, observer) =>
        {
            current = observer;
            return EmptyDisposable.Instance;
        });
        var subscription = PrimitivesObservableCompatibilityExtensions.Retry(source).Subscribe(new TopicStreamRecorder<int>());

        subscription.Dispose();
        current!.OnError(new InvalidOperationException("late"));

        await Assert.That(source.SubscribeCount).IsEqualTo(1);
    }
}
