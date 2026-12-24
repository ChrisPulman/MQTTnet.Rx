// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using ReactiveUI.Primitives.Disposables;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Publishes each message once, in order, through the latest client.</summary>
/// <typeparam name="TClient">The client type.</typeparam>
/// <typeparam name="TResult">The result type.</typeparam>
/// <remarks>Messages wait in memory until a client is available. Like a combination of the latest values, the sequence
/// completes when both sources completed, or when one of them completed without a value.</remarks>
internal sealed class PublishSubscription<TClient, TResult> : IDisposable
    where TClient : class
    where TResult : class
{
    /// <summary>The number of times a connected client may fail to publish a message.</summary>
    private const int MaximumAttempts = 3;

    /// <summary>The time that messages in flight have to finish after disposal.</summary>
    private static readonly TimeSpan CompletionTime = TimeSpan.FromSeconds(2);

    /// <summary>Guards the state of the pipeline.</summary>
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Serializes the notifications of the observer.</summary>
#if NET9_0_OR_GREATER
    private readonly Lock _output = new();
#else
    private readonly object _output = new();
#endif

    /// <summary>Publishes messages.</summary>
    private readonly PublishTarget<TClient, TResult> _target;

    /// <summary>Receives the results.</summary>
    private readonly IObserver<TResult> _observer;

    /// <summary>The largest number of messages that are published at the same time.</summary>
    private readonly int _maxInFlight;

    /// <summary>The time source for the retries, or <see langword="null"/> to fail.</summary>
    private readonly TimeProvider? _retryClock;

    /// <summary>Spaces the retries.</summary>
    private readonly RetryBackoff _backoff;

    /// <summary>Holds the waiting messages in the order of their arrival.</summary>
    private readonly PriorityQueue<PendingMessage, long> _pending = new();

    /// <summary>Cancels the messages in flight.</summary>
    private readonly CancellationTokenSource _cancellation = new();

    /// <summary>The token of <see cref="_cancellation"/>, which stays usable after disposal.</summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>Owns the source subscriptions.</summary>
    private readonly MultipleDisposable _sources = [];

    /// <summary>Owns the timer of a delayed retry.</summary>
    private readonly SwapDisposable _timer = new();

    /// <summary>The latest client.</summary>
    private TClient? _client;

    /// <summary>The number of clients received.</summary>
    private int _clientVersion;

    /// <summary>The number of messages received.</summary>
    private long _messageCount;

    /// <summary>The number of messages in flight.</summary>
    private int _inFlight;

    /// <summary>Whether a thread starts waiting messages.</summary>
    private bool _isPumping;

    /// <summary>Whether waiting messages are held back until a retry is due.</summary>
    private bool _isPaused;

    /// <summary>Whether a message was given to a client.</summary>
    private bool _hasStarted;

    /// <summary>Whether a client reports results later.</summary>
    private bool _isObserving;

    /// <summary>Whether the client sequence completed.</summary>
    private bool _areClientsComplete;

    /// <summary>Whether the message sequence completed.</summary>
    private bool _areMessagesComplete;

    /// <summary>One after the pipeline ended.</summary>
    private int _isStopped;

    /// <summary>One after disposal.</summary>
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="PublishSubscription{TClient, TResult}"/> class.</summary>
    /// <param name="target">Publishes messages.</param>
    /// <param name="observer">Receives the results.</param>
    /// <param name="maxInFlight">The largest number of messages that are published at the same time.</param>
    /// <param name="retryClock">The time source for the retries, or <see langword="null"/> to fail.</param>
    internal PublishSubscription(
        PublishTarget<TClient, TResult> target,
        IObserver<TResult> observer,
        int maxInFlight,
        TimeProvider? retryClock)
    {
        _target = target;
        _observer = observer;
        _maxInFlight = maxInFlight;
        _retryClock = retryClock;
        _backoff = new(retryClock ?? TimeProvider.System);
        _cancellationToken = _cancellation.Token;
    }

    /// <inheritdoc/>
    /// <remarks>Messages in flight have a short time to finish. MQTTnet sends a packet in parts, so an immediate
    /// cancellation can leave a part of it on the connection, which the broker then closes.</remarks>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _ = TryStop();
        _timer.Dispose();
        _sources.Dispose();
        lock (_gate)
        {
            if (_inFlight == 0)
            {
                _cancellation.Dispose();
                return;
            }
        }

        _cancellation.CancelAfter(CompletionTime);
    }

    /// <summary>Subscribes to the sources.</summary>
    /// <param name="clients">The clients.</param>
    /// <param name="messages">Create the messages.</param>
    /// <returns>This subscription.</returns>
    internal PublishSubscription<TClient, TResult> Start(
        IObservable<TClient> clients,
        IObservable<Func<MqttApplicationMessage>> messages)
    {
        _sources.Add(clients.Subscribe(OnClient, Fail, OnClientsCompleted));
        _sources.Add(messages.Subscribe(OnMessage, Fail, OnMessagesCompleted));
        return this;
    }

    /// <summary>Uses a new client for the waiting messages.</summary>
    /// <param name="client">The client.</param>
    private void OnClient(TClient client)
    {
        lock (_gate)
        {
            _client = client;
            _clientVersion++;
            _isPaused = false;
        }

        Pump();
    }

    /// <summary>Records the end of the client sequence.</summary>
    private void OnClientsCompleted()
    {
        lock (_gate)
        {
            _areClientsComplete = true;
        }

        Pump();
    }

    /// <summary>Adds a message.</summary>
    /// <param name="factory">Creates the message.</param>
    private void OnMessage(Func<MqttApplicationMessage> factory)
    {
        lock (_gate)
        {
            _messageCount++;
            _pending.Enqueue(new(factory, _messageCount), _messageCount);
        }

        Pump();
    }

    /// <summary>Records the end of the message sequence.</summary>
    private void OnMessagesCompleted()
    {
        lock (_gate)
        {
            _areMessagesComplete = true;
        }

        Pump();
    }

    /// <summary>Starts every message that can be published now and completes the sequence when nothing is left.</summary>
    private void Pump()
    {
        lock (_gate)
        {
            if (_isPumping)
            {
                return;
            }

            _isPumping = true;
        }

        while (TryTake() is { } delivery)
        {
            _ = PublishAsync(delivery);
        }

        if (!IsFinished() || !TryStop())
        {
            return;
        }

        lock (_output)
        {
            _observer.OnCompleted();
        }

        Dispose();
    }

    /// <summary>Takes the next message when it can be published now.</summary>
    /// <returns>The message and its client, or <see langword="null"/> when the caller must stop pumping.</returns>
    private Delivery? TryTake()
    {
        lock (_gate)
        {
            if (Volatile.Read(ref _isStopped) == 0
                && !_isPaused
                && _client is { } client
                && _inFlight < Math.Min(_maxInFlight, _target.GetLimit(client))
                && _pending.TryDequeue(out var message, out _))
            {
                _inFlight++;
                var startsObservation = !_hasStarted && _target.ObserveResults is not null;
                _hasStarted = true;
                _isObserving |= startsObservation;
                return new(client, _clientVersion, message, startsObservation);
            }

            _isPumping = false;
            return null;
        }
    }

    /// <summary>Determines whether the pipeline can never emit again.</summary>
    /// <returns><see langword="true"/> when the sequence must complete.</returns>
    private bool IsFinished()
    {
        lock (_gate)
        {
            if ((_areClientsComplete && _client is null) || (_areMessagesComplete && _messageCount == 0))
            {
                return true;
            }

            var isIdle = _pending.Count == 0 && _inFlight == 0 && !_isObserving;
            return isIdle && _areClientsComplete && _areMessagesComplete;
        }
    }

    /// <summary>Claims the end of the sequence.</summary>
    /// <returns><see langword="true"/> for the first caller.</returns>
    private bool TryStop() => Interlocked.Exchange(ref _isStopped, 1) == 0;

    /// <summary>Publishes one message and emits its result.</summary>
    /// <param name="delivery">The message and its client.</param>
    /// <returns>A task that completes when the message was handled.</returns>
    private async Task PublishAsync(Delivery delivery)
    {
        TResult? result;
        try
        {
            if (delivery.StartsObservation)
            {
                ObserveResults(_target.ObserveResults!(delivery.Client));
            }

            result = await _target
                .PublishAsync(delivery.Client, delivery.Message.Create(), _cancellationToken)
                .ConfigureAwait(false);
            lock (_gate)
            {
                _backoff.Reset();
            }
        }
        catch (Exception exception)
        {
            if (_retryClock is null)
            {
                Fail(exception);
                return;
            }

            if (TryRepeat(delivery, exception, _retryClock))
            {
                Pump();
                return;
            }

            result = _target.CreateFailure(delivery.Message.Message, exception);
        }

        Emit(result);
        lock (_gate)
        {
            _inFlight--;
        }

        Pump();
    }

    /// <summary>Emits the results that a client reports later.</summary>
    /// <param name="results">The results.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ObserveResults(IObservable<TResult> results) =>
        _sources.Add((_retryClock is null ? results : results.Retry(_retryClock)).Subscribe(Emit, Fail, OnResultsCompleted));

    /// <summary>Records the end of the results that a client reports later.</summary>
    private void OnResultsCompleted()
    {
        lock (_gate)
        {
            _isObserving = false;
        }

        Pump();
    }

    /// <summary>Returns a failed message to the front of the waiting messages.</summary>
    /// <param name="delivery">The failed message and its client.</param>
    /// <param name="exception">The failure.</param>
    /// <param name="clock">The time source for the retries.</param>
    /// <returns><see langword="false"/> when the message was given up.</returns>
    private bool TryRepeat(in Delivery delivery, Exception exception, TimeProvider clock)
    {
        // A lost connection says nothing about the message, so only failures of a working client are counted.
        var isMessageFailure = exception is not MqttCommunicationException && _target.IsReady(delivery.Client);
        lock (_gate)
        {
            if (isMessageFailure && delivery.Message.CountFailure() == MaximumAttempts)
            {
                return false;
            }

            _inFlight--;
            _pending.Enqueue(delivery.Message, delivery.Message.Position);
            if (!_isPaused && delivery.ClientVersion == _clientVersion)
            {
                Pause(clock);
            }

            return true;
        }
    }

    /// <summary>Holds waiting messages back for the next delay.</summary>
    /// <param name="clock">The time source.</param>
    private void Pause(TimeProvider clock)
    {
        var delay = _backoff.NextDelay();
        if (delay == TimeSpan.Zero)
        {
            return;
        }

        _isPaused = true;
        _timer.Disposable = clock.CreateTimer(
            static state => ((PublishSubscription<TClient, TResult>)state!).Resume(),
            this,
            delay,
            Timeout.InfiniteTimeSpan);
    }

    /// <summary>Publishes the waiting messages again.</summary>
    private void Resume()
    {
        lock (_gate)
        {
            _isPaused = false;
        }

        Pump();
    }

    /// <summary>Emits a result.</summary>
    /// <param name="result">The result, or <see langword="null"/> to emit nothing.</param>
    private void Emit(TResult? result)
    {
        if (result is null)
        {
            return;
        }

        try
        {
            lock (_output)
            {
                if (Volatile.Read(ref _isStopped) == 0)
                {
                    _observer.OnNext(result);
                }
            }
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    /// <summary>Ends the sequence with a failure.</summary>
    /// <param name="exception">The failure.</param>
    private void Fail(Exception exception)
    {
        if (!TryStop())
        {
            return;
        }

        lock (_output)
        {
            _observer.OnError(exception);
        }

        Dispose();
    }

    /// <summary>Represents a message that is published through a client.</summary>
    /// <param name="Client">The client.</param>
    /// <param name="ClientVersion">The number of clients received before the message was taken.</param>
    /// <param name="Message">The message.</param>
    /// <param name="StartsObservation">Whether to observe the results that the client reports later.</param>
    private readonly record struct Delivery(
        TClient Client,
        int ClientVersion,
        PendingMessage Message,
        bool StartsObservation);

    /// <summary>Holds a message that was not published yet.</summary>
    /// <param name="factory">Creates the message.</param>
    /// <param name="position">The position of the message in its sequence.</param>
    private sealed class PendingMessage(Func<MqttApplicationMessage> factory, long position)
    {
        /// <summary>The number of failures caused by the message.</summary>
        private int _failures;

        /// <summary>Gets the position of the message in its sequence.</summary>
        public long Position { get; } = position;

        /// <summary>Gets the created message.</summary>
        public MqttApplicationMessage? Message { get; private set; }

        /// <summary>Gets the message and creates it when needed.</summary>
        /// <returns>The message.</returns>
        public MqttApplicationMessage Create() => Message ??= factory();

        /// <summary>Counts a failure caused by the message.</summary>
        /// <returns>The number of failures.</returns>
        public int CountFailure()
        {
            _failures++;
            return _failures;
        }
    }
}
