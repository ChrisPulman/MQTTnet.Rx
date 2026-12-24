// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Records the notifications of a topic stream and signals when enough of them arrived.</summary>
/// <typeparam name="T">The observed value type.</typeparam>
internal sealed class TopicStreamRecorder<T> : IObserver<T>
{
    /// <summary>The longest time a test waits for a notification.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>Guards the recorded notifications.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the received values.</summary>
    private readonly List<T> _values = [];

    /// <summary>Stores the tests that wait for a number of values.</summary>
    private readonly List<(int Count, TaskCompletionSource Signal)> _waiters = [];

    /// <summary>Signals the terminal error.</summary>
    private readonly TaskCompletionSource<Exception> _error = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Signals successful completion.</summary>
    private readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets a copy of the values received so far.</summary>
    internal T[] Values
    {
        get
        {
            lock (_gate)
            {
                return [.. _values];
            }
        }
    }

    /// <summary>Gets a value indicating whether an error was received.</summary>
    internal bool HasError => _error.Task.IsCompleted;

    /// <summary>Gets the action that runs for every value before it is recorded.</summary>
    internal Action<T>? OnValue { get; init; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void IObserver<T>.OnCompleted() => _completed.TrySetResult();

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void IObserver<T>.OnError(Exception error) => _error.TrySetResult(error);

    /// <inheritdoc/>
    void IObserver<T>.OnNext(T value)
    {
        OnValue?.Invoke(value);
        lock (_gate)
        {
            _values.Add(value);
            foreach (var (count, signal) in _waiters)
            {
                if (_values.Count >= count)
                {
                    _ = signal.TrySetResult();
                }
            }
        }
    }

    /// <summary>Waits until the stream delivered a number of values.</summary>
    /// <param name="count">The number of values.</param>
    /// <returns>The values received so far.</returns>
    internal async Task<T[]> WaitForCountAsync(int count)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_values.Count >= count)
            {
                return [.. _values];
            }

            _waiters.Add((count, signal));
        }

        await signal.Task.WaitAsync(WaitLimit);
        return Values;
    }

    /// <summary>Waits for the terminal error.</summary>
    /// <returns>The received error.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task<Exception> WaitForErrorAsync() => _error.Task.WaitAsync(WaitLimit);

    /// <summary>Waits for successful completion.</summary>
    /// <returns>A task that completes with the stream.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task WaitForCompletionAsync() => _completed.Task.WaitAsync(WaitLimit);
}
