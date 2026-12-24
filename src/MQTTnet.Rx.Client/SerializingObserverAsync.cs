// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Async;
using PrimitivesResult = ReactiveUI.Primitives.Result;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Projects notifications one at a time, also when the source raises them concurrently.</summary>
/// <typeparam name="TSource">The source element type.</typeparam>
/// <typeparam name="TResult">The projected element type.</typeparam>
/// <param name="observer">The observer that receives projected elements.</param>
/// <param name="selector">Projects one element.</param>
internal sealed class SerializingObserverAsync<TSource, TResult>(
    IObserverAsync<TResult> observer,
    Func<TSource, CancellationToken, ValueTask<TResult>> selector) : IObserverAsync<TSource>
{
    /// <summary>Completes when the most recent notification has been delivered.</summary>
    private Task _tail = Task.CompletedTask;

    /// <inheritdoc/>
    public async ValueTask OnNextAsync(TSource value, CancellationToken cancellationToken)
    {
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await Interlocked.Exchange(ref _tail, delivered.Task).ConfigureAwait(false);
        try
        {
            var result = await selector(value, cancellationToken).ConfigureAwait(false);
            await observer.OnNextAsync(result, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            delivered.SetResult();
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask OnErrorResumeAsync(Exception error, CancellationToken cancellationToken) =>
        observer.OnErrorResumeAsync(error, cancellationToken);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask OnCompletedAsync(PrimitivesResult result) => observer.OnCompletedAsync(result);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask DisposeAsync() => observer.DisposeAsync();
}
