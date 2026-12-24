// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Reads values one after the other without an end.</summary>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="read">Waits for the next value. It is not called again before the value is processed.</param>
internal sealed class RepeatedReads<T>(Func<CancellationToken, ValueTask<T>> read) : IAsyncEnumerable<T>
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken) =>
        new Enumerator(read, cancellationToken);

    /// <summary>Holds the most recent value.</summary>
    /// <param name="read">Waits for the next value.</param>
    /// <param name="cancellationToken">Cancels waiting.</param>
    private sealed class Enumerator(
        Func<CancellationToken, ValueTask<T>> read,
        CancellationToken cancellationToken) : IAsyncEnumerator<T>
    {
        /// <inheritdoc/>
        public T Current { get; private set; } = default!;

        /// <inheritdoc/>
        public async ValueTask<bool> MoveNextAsync()
        {
            Current = await read(cancellationToken).ConfigureAwait(false);
            return true;
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
