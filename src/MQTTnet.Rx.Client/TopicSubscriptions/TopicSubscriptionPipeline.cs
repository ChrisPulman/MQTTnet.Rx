// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Disposables;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Delivers the messages of several topic filters from every client of a client sequence.</summary>
/// <typeparam name="TClient">The client type.</typeparam>
/// <param name="requests">The requested topic filters.</param>
/// <param name="retryOnError">Whether failures are retried instead of forwarded.</param>
/// <param name="schedule">The delays between attempts.</param>
/// <param name="getRegistry">Gets the topic hubs of a client.</param>
/// <param name="listeningSince">The timestamp up to which messages are too old for the observer.</param>
/// <param name="observer">The observer that receives the messages.</param>
internal sealed class TopicSubscriptionPipeline<TClient>(
    IReadOnlyList<TopicSubscriptionRequest> requests,
    bool retryOnError,
    RetrySchedule schedule,
    Func<TClient, TopicHubRegistry> getRegistry,
    long listeningSince,
    IObserver<MqttApplicationMessageReceivedEventArgs> observer) : IObserver<TClient>, ITopicSubscriber, IDisposable
    where TClient : class
{
    /// <summary>Keeps the notifications of the observer in order. It is taken before every other lock.</summary>
    private readonly Lock _delivery = new();

    /// <summary>Guards the fields of this pipeline.</summary>
    private readonly Lock _state = new();

    /// <summary>Stores the clients in use.</summary>
    private readonly HashSet<TClient> _clients = [with(ReferenceEqualityComparer.Instance)];

    /// <summary>Holds the subscription to the client sequence.</summary>
    private readonly SingleDisposable _source = new();

    /// <summary>Stores the messages that a hub can offer although the observer received them already.</summary>
    private readonly HashSet<MqttApplicationMessageReceivedEventArgs> _delivered = [with(ReferenceEqualityComparer.Instance)];

    /// <summary>Holds the uses of the topic hubs of all clients.</summary>
    private MultipleDisposable _leases = [];

    /// <summary>Whether the observer received its last notification.</summary>
    private bool _ended;

    /// <inheritdoc/>
    public bool RetryOnError => retryOnError;

    /// <inheritdoc/>
    public long ListeningSince => listeningSince;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _ = TryEnd();

    /// <inheritdoc/>
    public void OnCompleted()
    {
        lock (_delivery)
        {
            lock (_state)
            {
                if (_ended || _clients.Count > 0)
                {
                    return;
                }

                _ended = true;
            }

            observer.OnCompleted();
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void OnError(Exception error) => OnFailure(error);

    /// <inheritdoc/>
    public void OnFailure(Exception error)
    {
        lock (_delivery)
        {
            if (!TryEnd())
            {
                return;
            }

            observer.OnError(error);
        }
    }

    /// <inheritdoc/>
    public void OnMessage(MqttApplicationMessageReceivedEventArgs message)
    {
        lock (_delivery)
        {
            if (_ended)
            {
                return;
            }

            observer.OnNext(message);
        }
    }

    /// <inheritdoc/>
    public void OnReleased(MqttApplicationMessageReceivedEventArgs message)
    {
        lock (_state)
        {
            _ = _delivered.Add(message);
        }
    }

    /// <summary>Subscribes to the topic filters on a client that is not in use yet.</summary>
    /// <param name="value">The client.</param>
    public void OnNext(TClient value)
    {
        lock (_delivery)
        {
            MultipleDisposable leases;
            lock (_state)
            {
                if (_ended || !_clients.Add(value))
                {
                    return;
                }

                leases = _leases;
            }

            try
            {
                SubscribeToTopics(getRegistry(value), leases);
            }
            catch (Exception exception)
            {
                OnFailure(exception);
            }
        }
    }

    /// <summary>Subscribes to the client sequence.</summary>
    /// <param name="clients">The client sequence.</param>
    internal void Start(IObservable<TClient> clients)
    {
        var source = retryOnError ? new BackoffRetryObservable<TClient>(clients, schedule, _ => ReleaseClients()) : clients;
        _source.Create(source.Subscribe(this));
    }

    /// <summary>Subscribes to the topic filters.</summary>
    /// <param name="registry">The topic hubs of the client.</param>
    /// <param name="leases">Receives the uses of the hubs. It is disposed when this pipeline releases its clients.</param>
    /// <exception cref="InvalidOperationException">Another pipeline uses a topic filter with different options.</exception>
    private void SubscribeToTopics(TopicHubRegistry registry, MultipleDisposable leases)
    {
        for (var index = 0; index < requests.Count && !leases.IsDisposed; index++)
        {
            leases.Add(registry.Acquire(requests[index], this, schedule, out var lastMessage));

            // A client sequence that starts again must not repeat the messages that arrived before. When the hub was
            // released meanwhile, it reported this message although nobody received it yet.
            if (lastMessage is not null && (TryClaim(lastMessage) || leases.IsDisposed))
            {
                OnMessage(lastMessage);
            }
        }
    }

    /// <summary>Claims the delivery of a message that a hub offers to a new subscriber.</summary>
    /// <param name="message">The message.</param>
    /// <returns><see langword="false"/> when the observer received the message already.</returns>
    private bool TryClaim(MqttApplicationMessageReceivedEventArgs message)
    {
        lock (_state)
        {
            return _delivered.Add(message);
        }
    }

    /// <summary>Ends this pipeline.</summary>
    /// <returns><see langword="true"/> when the pipeline was active before.</returns>
    private bool TryEnd()
    {
        lock (_state)
        {
            if (_ended)
            {
                return false;
            }

            _ended = true;
        }

        // The broker subscriptions are released first, because the end of the client sequence can close the client.
        ReleaseClients();
        _source.Dispose();
        return true;
    }

    /// <summary>Releases the topic hubs of every client.</summary>
    private void ReleaseClients()
    {
        MultipleDisposable leases;
        lock (_state)
        {
            leases = _leases;
            if (_clients.Count > 0)
            {
                _delivered.Clear();
            }

            _leases = [];
            _clients.Clear();
        }

        leases.Dispose();
    }
}
