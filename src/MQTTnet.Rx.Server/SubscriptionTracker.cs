// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MQTTnet.Packets;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Reports the subscriptions of every session after every change.</summary>
/// <remarks>
/// The broker never waits for a reader. Every event is queued and applied in order. Changes that happen during a read are
/// combined.
/// </remarks>
internal sealed class SubscriptionTracker : IServerTracker<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>>
{
    /// <summary>Queues the changes that are not applied yet.</summary>
    private readonly Channel<Func<SubscriptionIndex, bool>> _changes =
        System.Threading.Channels.Channel.CreateUnbounded<Func<SubscriptionIndex, bool>>();

    /// <summary>Holds the subscriptions after the applied changes.</summary>
    private readonly SubscriptionIndex _index = new();

    /// <summary>The observed broker.</summary>
    private readonly MqttServer _server;

    /// <summary>Tracks the first read.</summary>
    private bool _started;

    /// <summary>Initializes a new instance of the <see cref="SubscriptionTracker"/> class.</summary>
    /// <param name="server">The observed broker.</param>
    internal SubscriptionTracker(MqttServer server)
    {
        _server = server;
        server.ClientConnectedAsync += OnConnectedAsync;
        server.ClientSubscribedTopicAsync += OnSubscribedAsync;
        server.InterceptingUnsubscriptionAsync += OnUnsubscribingAsync;
        server.ClientUnsubscribedTopicAsync += OnUnsubscribedAsync;
        server.SessionDeletedAsync += OnSessionDeletedAsync;
        server.StoppedAsync += OnStoppedAsync;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.ClientConnectedAsync -= OnConnectedAsync;
        _server.ClientSubscribedTopicAsync -= OnSubscribedAsync;
        _server.InterceptingUnsubscriptionAsync -= OnUnsubscribingAsync;
        _server.ClientUnsubscribedTopicAsync -= OnUnsubscribedAsync;
        _server.SessionDeletedAsync -= OnSessionDeletedAsync;
        _server.StoppedAsync -= OnStoppedAsync;
    }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>> ReadAsync(
        CancellationToken cancellationToken)
    {
        if (!_started)
        {
            _started = true;
            return _index.ToSnapshot();
        }

        var isChanged = false;
        while (!isChanged)
        {
            _ = await _changes.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false);
            while (_changes.Reader.TryRead(out var change))
            {
                isChanged |= change(_index);
            }
        }

        return _index.ToSnapshot();
    }

    /// <summary>Queues a connected client.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnConnectedAsync(ClientConnectedEventArgs eventArgs) =>
        QueueAsync(index => index.Connect(eventArgs.ClientId, eventArgs.SessionItems));

    /// <summary>Queues a new or changed subscription.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnSubscribedAsync(ClientSubscribedTopicEventArgs eventArgs) =>
        QueueAsync(index => index.Subscribe(eventArgs.ClientId, eventArgs.SessionItems, eventArgs.TopicFilter));

    /// <summary>Queues a request to remove a subscription.</summary>
    /// <param name="eventArgs">The event data, which receives the decision of the broker.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnUnsubscribingAsync(InterceptingUnsubscriptionEventArgs eventArgs) =>
        QueueAsync(index => index.RequestUnsubscription(eventArgs));

    /// <summary>Queues the end of a request to remove a subscription.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnUnsubscribedAsync(ClientUnsubscribedTopicEventArgs eventArgs) =>
        QueueAsync(index => index.Unsubscribe(eventArgs.ClientId, eventArgs.SessionItems, eventArgs.TopicFilter));

    /// <summary>Queues a deleted session.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnSessionDeletedAsync(SessionDeletedEventArgs eventArgs) =>
        QueueAsync(index => index.Delete(eventArgs.Id, eventArgs.SessionItems));

    /// <summary>Queues the end of every session.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnStoppedAsync(EventArgs eventArgs) => QueueAsync(static index => index.Clear());

    /// <summary>Queues a change.</summary>
    /// <param name="change">Applies the change and returns whether the subscriptions changed.</param>
    /// <returns>A completed task.</returns>
    private Task QueueAsync(Func<SubscriptionIndex, bool> change)
    {
        _ = _changes.Writer.TryWrite(change);
        return Task.CompletedTask;
    }
}
