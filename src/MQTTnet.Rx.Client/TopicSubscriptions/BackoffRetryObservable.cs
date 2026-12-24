// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives.Disposables;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Subscribes to a source again after each error, with a growing delay.</summary>
/// <typeparam name="T">The source element type.</typeparam>
/// <param name="source">The source to repeat.</param>
/// <param name="schedule">The delays between subscriptions.</param>
/// <param name="onError">The action that runs for each source error.</param>
internal sealed class BackoffRetryObservable<T>(IObservable<T> source, RetrySchedule schedule, Action<Exception> onError) : IObservable<T>
{
    /// <inheritdoc/>
    public IDisposable Subscribe(IObserver<T> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        var subscription = new RetrySubscription(source, schedule, onError, observer);
        subscription.SubscribeToSource();
        return subscription;
    }

    /// <summary>Owns the current source subscription and the wait for the next one.</summary>
    /// <param name="source">The source to repeat.</param>
    /// <param name="schedule">The delays between subscriptions.</param>
    /// <param name="onError">The action that runs for each source error.</param>
    /// <param name="observer">The observer that receives the values.</param>
    private sealed class RetrySubscription(IObservable<T> source, RetrySchedule schedule, Action<Exception> onError, IObserver<T> observer)
        : IObserver<T>,
            IDisposable
    {
        /// <summary>Holds the current source subscription.</summary>
        private readonly SwapDisposable _subscription = new();

        /// <summary>Completes when this subscription is disposed.</summary>
        private readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Counts consecutive failures without a value in between.</summary>
        private int _failures;

        /// <summary>Gets a value indicating whether the observer ended the subscription.</summary>
        private bool IsDisposed => _disposed.Task.IsCompleted;

        /// <inheritdoc/>
        public void Dispose()
        {
            _ = _disposed.TrySetResult();
            _subscription.Dispose();
        }

        /// <inheritdoc/>
        public void OnCompleted()
        {
            if (IsDisposed)
            {
                return;
            }

            observer.OnCompleted();
        }

        /// <inheritdoc/>
        public void OnError(Exception error)
        {
            if (IsDisposed)
            {
                return;
            }

            onError(error);
            _failures++;
            _ = ResubscribeAsync();
        }

        /// <inheritdoc/>
        public void OnNext(T value)
        {
            if (IsDisposed)
            {
                return;
            }

            _failures = 0;
            observer.OnNext(value);
        }

        /// <summary>Replaces the current source subscription.</summary>
        internal void SubscribeToSource()
        {
            var slot = new SingleDisposable();
            _subscription.Disposable = slot;
            try
            {
                slot.Create(source.Subscribe(this));
            }
            catch (Exception exception)
            {
                OnError(exception);
            }
        }

        /// <summary>Waits and subscribes to the source again.</summary>
        /// <returns>A task that completes with the new subscription or with the end of this subscription.</returns>
        private async Task ResubscribeAsync()
        {
            await schedule.WaitAsync(_failures, _disposed.Task).ConfigureAwait(false);
            if (IsDisposed)
            {
                return;
            }

            SubscribeToSource();
        }
    }
}
