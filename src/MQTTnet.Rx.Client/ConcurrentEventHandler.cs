// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives.Async;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Delivers events that MQTTnet can raise at the same time one after another.</summary>
/// <typeparam name="T">The type of the event data.</typeparam>
/// <param name="observer">The observer that receives the event data. It ignores values that arrive while it is busy.</param>
/// <param name="cancellationToken">Ends the delivery.</param>
internal sealed class ConcurrentEventHandler<T>(IObserverAsync<T> observer, CancellationToken cancellationToken)
{
    /// <summary>Completes when the most recent event was delivered.</summary>
    private Task _tail = Task.CompletedTask;

    /// <summary>Delivers one event after all earlier ones.</summary>
    /// <param name="args">The event data.</param>
    /// <returns>The delivery. When the observer is still busy with an earlier event, the task is complete already, so
    /// that an observer which causes another event does not wait for itself.</returns>
    internal Task HandleAsync(T args)
    {
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var earlier = Interlocked.Exchange(ref _tail, delivered.Task);
        var isIdle = earlier.IsCompleted;
        var delivery = DeliverAsync(args, earlier, delivered);
        return isIdle ? delivery : Task.CompletedTask;
    }

    /// <summary>Waits for the earlier events and delivers one event.</summary>
    /// <param name="args">The event data.</param>
    /// <param name="earlier">Completes when the earlier events were delivered.</param>
    /// <param name="delivered">Receives the end of this delivery.</param>
    /// <returns>A task that completes when the observer handled the event.</returns>
    private async Task DeliverAsync(T args, Task earlier, TaskCompletionSource delivered)
    {
        await earlier.ConfigureAwait(false);
        try
        {
            await observer.OnNextAsync(args, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            delivered.SetResult();
        }
    }
}
