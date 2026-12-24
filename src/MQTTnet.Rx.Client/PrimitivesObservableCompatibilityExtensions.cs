// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Disposables;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
using RxLinq = System.Reactive.Linq;
#else
using ReactiveUI.Primitives.Signals;
using RxLinq = MQTTnet.Rx.Client.Linq;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides observable operations retained for System.Reactive compatibility.</summary>
internal static class PrimitivesObservableCompatibilityExtensions
{
    /// <summary>Provides missing compatibility operations for an observable sequence.</summary>
    /// <typeparam name="T">The source observable element type.</typeparam>
    /// <param name="source">The observable sequence to extend.</param>
    extension<T>(IObservable<T> source)
    {
        /// <summary>Resubscribes to the source after every source error, at growing intervals.</summary>
        /// <returns>A sequence that resubscribes after every source error.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<T> Retry() => source.Retry(TimeProvider.System);

        /// <summary>Resubscribes to the source after every source error, at growing intervals.</summary>
        /// <param name="timeProvider">The time source.</param>
        /// <returns>A sequence that resubscribes after every source error.</returns>
        internal IObservable<T> Retry(TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(source);
            return Signal.Create<T>(observer => new RetrySubscription<T>(source, observer, timeProvider).Start());
        }

        /// <summary>Subscribes to the source again after each error, with a growing delay.</summary>
        /// <returns>A sequence that resubscribes after every source error.</returns>
        internal IObservable<T> RetryWithBackoff()
        {
            ArgumentNullException.ThrowIfNull(source);
            return new BackoffRetryObservable<T>(source, RetrySchedule.Default, static _ => { });
        }

        /// <summary>Moves serialized observer notifications to the default task scheduler.</summary>
        /// <returns>A sequence whose observer callbacks run on the task pool.</returns>
        internal IObservable<T> ObserveOnTaskPool()
        {
            ArgumentNullException.ThrowIfNull(source);
            return Signal.Create<T>(observer => new TaskPoolObserver<T>(source, observer).Start());
        }

        /// <summary>Groups source elements by key. A group with subscribers outlives the outer subscription.</summary>
        /// <typeparam name="TKey">The group key type.</typeparam>
        /// <param name="keySelector">The function that selects a key for each source element.</param>
        /// <returns>A sequence that emits one live group for each distinct key.</returns>
        internal IObservable<RxLinq.IGroupedObservable<TKey, T>> GroupBy<TKey>(
            Func<T, TKey> keySelector)
            where TKey : notnull
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(keySelector);

            return Signal.Create<RxLinq.IGroupedObservable<TKey, T>>(observer =>
                new GroupBySubscription<TKey, T>(observer, keySelector).Start(source));
        }
    }

    /// <summary>Creates a cancellation-aware unit-valued signal from an asynchronous operation.</summary>
    /// <param name="operation">The operation to invoke for each subscription.</param>
    /// <returns>A signal that emits unit after the operation succeeds.</returns>
    internal static IObservable<RxUnit> FromTask(Func<CancellationToken, Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return Signal.FromAsync(async cancellationToken =>
        {
            await operation(cancellationToken).ConfigureAwait(false);
            return RxUnit.Default;
        });
    }

    /// <summary>Creates a unit-valued signal from an asynchronous operation.</summary>
    /// <param name="operation">The operation to invoke for each subscription.</param>
    /// <returns>A signal that emits unit after the operation succeeds.</returns>
    internal static IObservable<RxUnit> FromTask(Func<Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return Signal.FromAsync(async () =>
        {
            await operation().ConfigureAwait(false);
            return RxUnit.Default;
        });
    }

    /// <summary>Represents one queued task-pool notification.</summary>
    /// <typeparam name="T">The notification value type.</typeparam>
    /// <param name="Value">The next value.</param>
    /// <param name="Error">The terminal error.</param>
    /// <param name="IsCompleted">Whether this is a successful terminal notification.</param>
    private readonly record struct TaskPoolNotification<T>(
        T? Value,
        Exception? Error,
        bool IsCompleted)
    {
        /// <summary>Creates a successful terminal notification.</summary>
        /// <returns>The terminal notification.</returns>
        public static TaskPoolNotification<T> Completed() => new(default, null, true);

        /// <summary>Creates a failed terminal notification.</summary>
        /// <param name="error">The terminal error.</param>
        /// <returns>The terminal notification.</returns>
        public static TaskPoolNotification<T> Failure(Exception error) =>
            new(default, error, false);

        /// <summary>Creates a next-value notification.</summary>
        /// <param name="value">The next value.</param>
        /// <returns>The next-value notification.</returns>
        public static TaskPoolNotification<T> Next(T value) => new(value, null, false);
    }

    /// <summary>Coordinates an unbounded, stack-safe retry subscription.</summary>
    /// <typeparam name="T">The sequence element type.</typeparam>
    /// <param name="source">The source sequence.</param>
    /// <param name="observer">The downstream observer.</param>
    /// <param name="timeProvider">The time source.</param>
    private sealed class RetrySubscription<T>(IObservable<T> source, IObserver<T> observer, TimeProvider timeProvider)
        : IObserver<T>,
            IDisposable
    {
        /// <summary>Spaces consecutive resubscriptions.</summary>
        private readonly RetryBackoff _backoff = new(timeProvider);

        /// <summary>Owns the current source subscription.</summary>
        private readonly SwapDisposable _subscription = new();

        /// <summary>Owns the timer of a delayed resubscription.</summary>
        private readonly SwapDisposable _timer = new();

        /// <summary>Tracks whether disposal has been requested.</summary>
        private int _disposed;

        /// <summary>Serializes synchronous and asynchronous resubscription requests.</summary>
        private int _work;

        /// <summary>Starts the initial source subscription.</summary>
        /// <returns>This retry lifetime.</returns>
        public RetrySubscription<T> Start()
        {
            Resubscribe();
            return this;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            _timer.Dispose();
            _subscription.Dispose();
        }

        /// <inheritdoc/>
        public void OnCompleted()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            observer.OnCompleted();
            Dispose();
        }

        /// <inheritdoc/>
        public void OnError(Exception error)
        {
            var delay = _backoff.NextDelay();
            if (delay == TimeSpan.Zero)
            {
                Resubscribe();
                return;
            }

            _timer.Disposable = timeProvider.CreateTimer(
                static state => ((RetrySubscription<T>)state!).Resubscribe(),
                this,
                delay,
                Timeout.InfiniteTimeSpan);
        }

        /// <inheritdoc/>
        public void OnNext(T value)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            observer.OnNext(value);
        }

        /// <summary>Queues a source subscription without recursive growth for synchronous failures.</summary>
        private void Resubscribe()
        {
            if (Interlocked.Increment(ref _work) != 1)
            {
                return;
            }

            do
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    _ = Interlocked.Exchange(ref _work, 0);
                    return;
                }

                try
                {
                    _subscription.Disposable = source.Subscribe(this);
                }
                catch (Exception exception)
                {
                    OnError(exception);
                }
            } while (Interlocked.Decrement(ref _work) != 0);
        }
    }

    /// <summary>Serializes source notifications through the default task scheduler.</summary>
    /// <typeparam name="T">The sequence element type.</typeparam>
    /// <param name="source">The source sequence.</param>
    /// <param name="observer">The downstream observer.</param>
    private sealed class TaskPoolObserver<T>(IObservable<T> source, IObserver<T> observer)
        : IObserver<T>,
            IDisposable
    {
        /// <summary>Owns the source subscription.</summary>
        private readonly SingleDisposable _subscription = new();

        /// <summary>Queues notifications in their source order.</summary>
        private readonly System.Collections.Concurrent.ConcurrentQueue<
            TaskPoolNotification<T>
        > _queue = new();

        /// <summary>Tracks whether disposal has been requested.</summary>
        private int _disposed;

        /// <summary>Coordinates drain scheduling.</summary>
        private int _work;

        /// <summary>Starts the source subscription.</summary>
        /// <returns>This observer lifetime.</returns>
        public TaskPoolObserver<T> Start()
        {
            _subscription.Create(source.Subscribe(this));
            return this;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            _subscription.Dispose();
            _queue.Clear();
        }

        /// <inheritdoc/>
        public void OnCompleted()
        {
            _queue.Enqueue(TaskPoolNotification<T>.Completed());
            ScheduleDrain();
        }

        /// <inheritdoc/>
        public void OnError(Exception error)
        {
            _queue.Enqueue(TaskPoolNotification<T>.Failure(error));
            ScheduleDrain();
        }

        /// <inheritdoc/>
        public void OnNext(T value)
        {
            _queue.Enqueue(TaskPoolNotification<T>.Next(value));
            ScheduleDrain();
        }

        /// <summary>Drains pending notifications on the task pool.</summary>
        private void Drain()
        {
            var missed = 1;
            do
            {
                while (_queue.TryDequeue(out var notification))
                {
                    if (notification.Error is not null)
                    {
                        observer.OnError(notification.Error);
                        Dispose();
                        return;
                    }

                    if (notification.IsCompleted)
                    {
                        observer.OnCompleted();
                        Dispose();
                        return;
                    }

                    if (!TryDeliver(notification.Value!))
                    {
                        return;
                    }
                }

                missed = Interlocked.Add(ref _work, -missed);
            } while (missed != 0);
        }

        /// <summary>Delivers a value and ends the sequence with an error when the observer throws.</summary>
        /// <param name="value">The value to deliver.</param>
        /// <returns><see langword="true"/> while the sequence is active.</returns>
        private bool TryDeliver(T value)
        {
            try
            {
                observer.OnNext(value);
                return Volatile.Read(ref _disposed) == 0;
            }
            catch (Exception exception)
            {
                Dispose();
                observer.OnError(exception);
                return false;
            }
        }

        /// <summary>Schedules a drain if no drain is already active.</summary>
        private void ScheduleDrain()
        {
            if (Volatile.Read(ref _disposed) != 0 || Interlocked.Increment(ref _work) != 1)
            {
                return;
            }

            _ = Task.Factory.StartNew(
                static state => ((TaskPoolObserver<T>)state!).Drain(),
                this,
                CancellationToken.None,
                TaskCreationOptions.DenyChildAttach,
                TaskScheduler.Default);
        }
    }
}
