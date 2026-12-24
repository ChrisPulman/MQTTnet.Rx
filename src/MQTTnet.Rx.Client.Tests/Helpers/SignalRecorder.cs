// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Records the values and the end of a synchronous or an asynchronous sequence.</summary>
/// <typeparam name="T">The value type.</typeparam>
internal sealed class SignalRecorder<T> : IObserver<T>, IObserverAsync<T>
{
    /// <summary>Holds the values that the test has not read yet.</summary>
    private readonly Channel<T> _values = System.Threading.Channels.Channel.CreateUnbounded<T>();

    /// <summary>Holds the end of the sequence.</summary>
    private readonly TaskCompletionSource<Exception?> _end = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <inheritdoc/>
    public void OnCompleted() => _ = _end.TrySetResult(null);

    /// <inheritdoc/>
    public ValueTask OnCompletedAsync(Result result)
    {
        _ = _end.TrySetResult(result.Exception);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public void OnError(Exception error) => _ = _end.TrySetResult(error);

    /// <inheritdoc/>
    public ValueTask OnErrorResumeAsync(Exception error, CancellationToken cancellationToken)
    {
        _ = _end.TrySetResult(error);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public void OnNext(T value) => _ = _values.Writer.TryWrite(value);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask OnNextAsync(T value, CancellationToken cancellationToken) => _values.Writer.WriteAsync(value, cancellationToken);

    /// <summary>Waits for the end of the sequence.</summary>
    /// <returns>The failure that ended the sequence, or <see langword="null"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task<Exception?> EndAsync() => _end.Task.WaitAsync(ServerTestSupport.Timeout);

    /// <summary>Waits for the next value.</summary>
    /// <returns>The next value.</returns>
    internal async Task<T> NextAsync()
    {
        using var cancellation = new CancellationTokenSource(ServerTestSupport.Timeout);
        return await _values.Reader.ReadAsync(cancellation.Token).ConfigureAwait(false);
    }

    /// <summary>Waits for the next value that satisfies a condition and discards the values before it.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns>The first matching value.</returns>
    internal async Task<T> NextAsync(Func<T, bool> condition)
    {
        while (true)
        {
            var value = await NextAsync().ConfigureAwait(false);
            if (condition(value))
            {
                return value;
            }
        }
    }
}
