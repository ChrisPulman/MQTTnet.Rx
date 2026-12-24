// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Records the notifications of an asynchronous observable.</summary>
/// <typeparam name="T">The element type.</typeparam>
internal sealed class RecordingObserverAsync<T> : IObserverAsync<T>
{
    /// <summary>Completes with the terminal result.</summary>
    private readonly TaskCompletionSource<Result> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets the received values.</summary>
    internal List<T> Values { get; } = [];

    /// <summary>Gets the resumable errors.</summary>
    internal List<Exception> Errors { get; } = [];

    /// <summary>Gets a value indicating whether the observer was disposed.</summary>
    internal bool IsDisposed { get; private set; }

    /// <summary>Gets the task that completes with the terminal result.</summary>
    internal Task<Result> Completion => _completion.Task;

    /// <inheritdoc/>
    public ValueTask OnNextAsync(T value, CancellationToken cancellationToken)
    {
        Values.Add(value);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask OnErrorResumeAsync(Exception error, CancellationToken cancellationToken)
    {
        Errors.Add(error);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask OnCompletedAsync(Result result)
    {
        _ = _completion.TrySetResult(result);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}
