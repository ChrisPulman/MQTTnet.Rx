// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Internal;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Contains the notification of observers and handlers.</summary>
internal sealed partial class ResilientMqttClient
{
    /// <summary>Invokes awaited handlers and lets their exceptions pass.</summary>
    /// <typeparam name="T">The notification type.</typeparam>
    /// <param name="handlers">The handlers.</param>
    /// <param name="args">The notification.</param>
    /// <param name="scope">The scope of the callback, or <see langword="null"/> when no background work waits for it.</param>
    /// <returns>A task that completes after all handlers completed.</returns>
    private static async Task InvokeHandlersAsync<T>(AsyncEvent<T> handlers, T args, CallbackScope? scope)
        where T : EventArgs
    {
        var notification = handlers.InvokeAsync(args);
        if (!notification.IsCompleted)
        {
            scope?.MarkAwaited();
        }

        await notification.ConfigureAwait(false);
    }

    /// <summary>Notifies observers and awaited handlers, and logs their exceptions.</summary>
    /// <typeparam name="T">The notification type.</typeparam>
    /// <param name="observers">The synchronous observers.</param>
    /// <param name="handlers">The awaited handlers.</param>
    /// <param name="args">The notification.</param>
    /// <param name="isBackgroundWork">Whether the background run or its publisher waits for this notification.</param>
    /// <returns>A task that completes after all handlers completed.</returns>
    private async Task RaiseAsync<T>(EventHandler<T>? observers, AsyncEvent<T> handlers, T args, bool isBackgroundWork)
        where T : EventArgs
    {
        if (observers is not null)
        {
            using (isBackgroundWork ? EnterCallback() : null)
            {
                NotifyObservers(observers, args);
            }
        }

        if (!handlers.HasHandlers)
        {
            return;
        }

        using var scope = isBackgroundWork ? EnterCallback() : null;
        await InvokeHandlersAsync(handlers, args, scope).ConfigureAwait(false);
    }

    /// <summary>Notifies synchronous observers one by one and logs their exceptions.</summary>
    /// <typeparam name="T">The notification type.</typeparam>
    /// <param name="observers">The observers.</param>
    /// <param name="args">The notification.</param>
    private void NotifyObservers<T>(EventHandler<T>? observers, T args)
        where T : EventArgs
    {
        if (observers is null)
        {
            return;
        }

        foreach (var observer in Delegate.EnumerateInvocationList(observers))
        {
            try
            {
                observer(this, args);
            }
            catch (Exception exception)
            {
                _logger.Error(exception, "An observer of a resilient client event failed.");
            }
        }
    }

    /// <summary>Removes all messages and subscriptions.</summary>
    private void ClearState()
    {
        _messageQueue.Replace([]);
        _subscriptions.Clear();
        RaisePendingCountChanged();
    }

    /// <summary>Marks the code that follows as a callback of the background work.</summary>
    /// <returns>The scope, which ends when it is disposed.</returns>
    private CallbackScope EnterCallback()
    {
        var scope = new CallbackScope();
        _callback.Value = scope;
        return scope;
    }

    /// <summary>Notifies observers that the number of pending messages may have changed.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RaisePendingCountChanged() => NotifyObservers(PendingApplicationMessagesCountChangedEvent, EventArgs.Empty);

    /// <summary>Forwards a received message and lets handler exceptions pass, because they prevent the acknowledgement.</summary>
    /// <param name="args">The received message.</param>
    /// <returns>A task that completes after all handlers completed.</returns>
    private async Task HandleApplicationMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        _ = TopicAliasResolver.For(InternalClient).Resolve(args);
        using (EnterCallback())
        {
            ApplicationMessageReceivedEvent?.Invoke(this, args);
        }

        using var scope = EnterCallback();
        await InvokeHandlersAsync(_applicationMessageReceivedEvent, args, scope).ConfigureAwait(false);
    }

    /// <summary>Forwards a connected notification to standard and awaited handlers.</summary>
    /// <param name="args">The connection details.</param>
    /// <returns>A task that completes after all awaited handlers complete.</returns>
    private Task HandleConnectedAsync(MqttClientConnectedEventArgs args)
    {
        Volatile.Write(ref _connectionClosed, new(TaskCreationOptions.RunContinuationsAsynchronously));
        return RaiseAsync(ConnectedEvent, _connectedEvent, args, true);
    }

    /// <summary>Forwards a disconnected notification to standard and awaited handlers.</summary>
    /// <param name="args">The disconnection details.</param>
    /// <returns>A task that completes after all awaited handlers complete.</returns>
    private Task HandleDisconnectedAsync(MqttClientDisconnectedEventArgs args)
    {
        if (args.ClientWasConnected)
        {
            _ = Interlocked.Exchange(ref _connectionClosed, null)?.TrySetResult();
        }

        // The client raises this event on its own, but the event inherits the scope of the call that closed the connection.
        _callback.Value = null;
        return RaiseAsync(DisconnectedEvent, _disconnectedEvent, args, false);
    }
}
