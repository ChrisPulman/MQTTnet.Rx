// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Describes a user callback that a background task of the resilient client runs.</summary>
/// <remarks>A callback that waits for the background task would wait for itself. The scope lets the stop operation
/// recognize this case.</remarks>
internal sealed class CallbackScope : IDisposable
{
    /// <summary>Completes when the background task starts to wait for the callback.</summary>
    private readonly TaskCompletionSource _awaited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Indicates whether the callback has returned.</summary>
    private volatile bool _isClosed;

    /// <summary>Gets a value indicating whether the callback still runs.</summary>
    internal bool IsActive => !_isClosed;

    /// <summary>Gets a task that completes when the background task starts to wait for the callback.</summary>
    internal Task Awaited => _awaited.Task;

    /// <inheritdoc/>
    public void Dispose() => _isClosed = true;

    /// <summary>Records that the background task waits for the callback.</summary>
    internal void MarkAwaited() => _ = _awaited.TrySetResult();
}
