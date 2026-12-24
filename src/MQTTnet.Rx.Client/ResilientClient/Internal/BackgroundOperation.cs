// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Tracks one background task that can be stopped once and awaited by many callers.</summary>
internal sealed class BackgroundOperation : IDisposable
{
    /// <summary>Guards the cancellation against the end of the work.</summary>
    private readonly Lock _gate = new();

    /// <summary>Requests the stop.</summary>
    private readonly CancellationTokenSource _stop;

    /// <summary>Completes after the background work ended.</summary>
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Indicates whether the background work ended.</summary>
    private bool _isEnded;

    /// <summary>Indicates whether a stop was requested.</summary>
    private volatile bool _isStopRequested;

    /// <summary>Initializes a new instance of the <see cref="BackgroundOperation"/> class.</summary>
    internal BackgroundOperation()
    {
        _stop = new();
        StopToken = _stop.Token;
    }

    /// <summary>Gets the token that is canceled when a stop is requested.</summary>
    internal CancellationToken StopToken { get; }

    /// <summary>Gets a task that completes after the background work ended.</summary>
    internal Task Completion => _completion.Task;

    /// <summary>Gets a value indicating whether the background work ended.</summary>
    internal bool IsCompleted => _completion.Task.IsCompleted;

    /// <summary>Gets a value indicating whether a stop was requested.</summary>
    internal bool IsStopRequested => _isStopRequested;

    /// <summary>Marks the background work as ended.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _isEnded = true;
            _stop.Dispose();
        }

        _ = _completion.TrySetResult();
    }

    /// <summary>Requests the stop without waiting for it. Cancellation callbacks run on other threads.</summary>
    internal void RequestStop()
    {
        lock (_gate)
        {
            _isStopRequested = true;
            if (!_isEnded)
            {
                _ = _stop.CancelAsync();
            }
        }
    }
}
