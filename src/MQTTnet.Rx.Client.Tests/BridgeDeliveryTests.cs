// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the delivery of the bridge from synchronous to asynchronous sequences.</summary>
public sealed class BridgeDeliveryTests
{
    /// <summary>The number of independent subscriptions.</summary>
    private const int Rounds = 3_000;

    /// <summary>The number of values sent in each round.</summary>
    private const int ValuesPerRound = 20;

    /// <summary>The longest time to wait for a round.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a value that arrives while the queue runs empty is delivered.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task EveryValueIsDeliveredOnceAndInOrderAsync()
    {
        for (var round = 0; round < Rounds; round++)
        {
            using var source = new TestSignal<int>();
            var observer = new YieldingObserver();
            await using var subscription = await source.ToAsyncSource().SubscribeAsync(observer, CancellationToken.None);
            await Task.Run(() =>
            {
                for (var value = 0; value < ValuesPerRound; value++)
                {
                    source.OnNext(value);
                    Thread.SpinWait(value * ValuesPerRound);
                }

                source.OnCompleted();
            });

            var values = await observer.Completion.WaitAsync(OperationTimeout);
            await Assert.That(values).IsEqualTo(ValuesPerRound);
            await Assert.That(observer.Overlaps).IsZero();
        }
    }

    /// <summary>Verifies that no value follows a resumable error in the synchronous sequence.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ErrorIsTheLastSynchronousNotificationAsync()
    {
        IObserverAsync<int>? source = null;
        var recorder = new TopicStreamRecorder<int>();
        using var subscription = SignalAsync.Create<int>((observer, _) =>
        {
            source = observer;
            return new(ReactiveUI.Primitives.Async.Disposables.DisposableAsync.Empty);
        }).ToObservable().Subscribe(recorder);

        await source!.OnNextAsync(1, CancellationToken.None);
        await source.OnErrorResumeAsync(new InvalidOperationException("resumable"), CancellationToken.None);
        await source.OnNextAsync(1, CancellationToken.None);

        await Assert.That(await recorder.WaitForErrorAsync()).IsTypeOf<InvalidOperationException>();
        await Assert.That(recorder.Values.Length).IsEqualTo(1);
    }

    /// <summary>Counts the values and the overlapping calls.</summary>
    private sealed class YieldingObserver : IObserverAsync<int>
    {
        /// <summary>Completes with the number of values.</summary>
        private readonly TaskCompletionSource<int> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The number of values in the expected order.</summary>
        private int _values;

        /// <summary>The number of active calls.</summary>
        private int _active;

        /// <summary>Gets the number of values received before the completion.</summary>
        public Task<int> Completion => _completion.Task;

        /// <summary>Gets the number of calls that started before the previous one ended.</summary>
        public int Overlaps { get; private set; }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        /// <inheritdoc/>
        public ValueTask OnCompletedAsync(ReactiveUI.Primitives.Result result)
        {
            _ = _completion.TrySetResult(_values);
            return ValueTask.CompletedTask;
        }

        /// <inheritdoc/>
        public ValueTask OnErrorResumeAsync(Exception error, CancellationToken cancellationToken)
        {
            _ = _completion.TrySetException(error);
            return ValueTask.CompletedTask;
        }

        /// <inheritdoc/>
        public async ValueTask OnNextAsync(int value, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _active) != 1)
            {
                Overlaps++;
            }

            await Task.Yield();
            if (value == _values)
            {
                _values++;
            }

            _ = Interlocked.Decrement(ref _active);
        }
    }
}
