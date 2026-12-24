// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Stores pending messages in publication order and lets one publisher wait for the oldest one.</summary>
internal sealed class ResilientMessageQueue
{
    /// <summary>Guards the messages and the waiting publisher.</summary>
    private readonly Lock _gate = new();

    /// <summary>The pending messages, oldest first.</summary>
    private readonly LinkedList<ResilientMqttApplicationMessage> _messages = [];

    /// <summary>Completes when a message arrives in the empty queue.</summary>
    private TaskCompletionSource? _arrival;

    /// <summary>Gets the number of pending messages.</summary>
    internal int Count
    {
        get
        {
            lock (_gate)
            {
                return _messages.Count;
            }
        }
    }

    /// <summary>Adds a message at the end.</summary>
    /// <param name="message">The message.</param>
    internal void Enqueue(ResilientMqttApplicationMessage message)
    {
        lock (_gate)
        {
            _ = _messages.AddLast(message);
            _ = _arrival?.TrySetResult();
            _arrival = null;
        }
    }

    /// <summary>Waits for the oldest message and leaves it in the queue.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The oldest message.</returns>
    internal async Task<ResilientMqttApplicationMessage> PeekAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task arrival;
            lock (_gate)
            {
                if (_messages.First is { } oldest)
                {
                    return oldest.Value;
                }

                _arrival ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
                arrival = _arrival.Task;
            }

            await arrival.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Removes the oldest message.</summary>
    /// <returns>The removed message, or <see langword="null"/> when the queue is empty.</returns>
    internal ResilientMqttApplicationMessage? RemoveOldest()
    {
        lock (_gate)
        {
            if (_messages.First is not { } oldest)
            {
                return null;
            }

            _messages.RemoveFirst();
            return oldest.Value;
        }
    }

    /// <summary>Removes the oldest message with an identifier.</summary>
    /// <param name="id">The message identifier.</param>
    internal void Remove(in Guid id)
    {
        lock (_gate)
        {
            var node = _messages.First;
            while (node is not null && node.Value.Id != id)
            {
                node = node.Next;
            }

            if (node is not null)
            {
                _messages.Remove(node);
            }
        }
    }

    /// <summary>Gets the pending messages.</summary>
    /// <returns>A copy of the messages, oldest first.</returns>
    internal List<ResilientMqttApplicationMessage> GetSnapshot()
    {
        lock (_gate)
        {
            return [.. _messages];
        }
    }

    /// <summary>Replaces all pending messages.</summary>
    /// <param name="messages">The new messages, oldest first.</param>
    internal void Replace(List<ResilientMqttApplicationMessage> messages)
    {
        lock (_gate)
        {
            _messages.Clear();
        }

        foreach (var message in messages)
        {
            Enqueue(message);
        }
    }
}
