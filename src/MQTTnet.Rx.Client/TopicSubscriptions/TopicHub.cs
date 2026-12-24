// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Shares one broker subscription between the pipelines of a client that use the same topic filter.</summary>
/// <param name="topic">The topic filter.</param>
/// <param name="client">The client operations.</param>
/// <param name="schedule">The delays between failed subscription requests.</param>
/// <param name="gate">The lock that guards every hub of the client.</param>
/// <param name="clock">The arrival times of the messages of the client.</param>
/// <param name="onClosed">The action that forgets this hub. It runs while the lock is held.</param>
/// <remarks>One worker at a time sends the requests, so that SUBSCRIBE and UNSUBSCRIBE never overtake each other.
/// The hub never calls a subscriber or the client while it holds the lock.</remarks>
internal sealed class TopicHub(
    string topic,
    ITopicSubscriptionClient client,
    RetrySchedule schedule,
    Lock gate,
    MessageArrivalClock clock,
    Action<string> onClosed)
{
    /// <summary>The filter that received topics match.</summary>
    private readonly string _filter = TopicMatching.GetTopicFilter(topic);

    /// <summary>The active uses of this hub. The array is replaced, never changed.</summary>
    private TopicLease[] _leases = [];

    /// <summary>The message that later subscribers receive first.</summary>
    private MqttApplicationMessageReceivedEventArgs? _lastMessage;

    /// <summary>The timestamp at which the last message arrived.</summary>
    private long _lastMessageTime;

    /// <summary>The attachment to the client. Only the worker uses it.</summary>
    private IDisposable? _attachment;

    /// <summary>The request that the broker accepted, while it is in force.</summary>
    private TopicSubscriptionRequest? _granted;

    /// <summary>The request in flight whose answer still counts.</summary>
    private SubscribeAttempt? _attempt;

    /// <summary>Ends the wait before the next attempt.</summary>
    private TaskCompletionSource _retryNow = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The number of consecutive failed requests.</summary>
    private int _failures;

    /// <summary>Whether the worker waited since the last failed request.</summary>
    private bool _waited;

    /// <summary>Whether the worker is active.</summary>
    private bool _running;

    /// <summary>Whether the broker may hold a subscription.</summary>
    private bool _requested;

    /// <summary>Whether an UNSUBSCRIBE must precede the next request.</summary>
    private bool _unsubscribePending;

    /// <summary>Defines the actions of the worker.</summary>
    private enum Step
    {
        /// <summary>The broker subscription is as requested.</summary>
        Idle = 0,

        /// <summary>The hub has no more subscribers.</summary>
        Close = 1,

        /// <summary>The broker subscription must be removed.</summary>
        Unsubscribe = 2,

        /// <summary>The next request is not due yet.</summary>
        Wait = 3,

        /// <summary>The broker subscription must be requested.</summary>
        Subscribe = 4,
    }

    /// <summary>Adds a subscriber. The caller holds the lock and calls <see cref="RunAsync"/> after releasing it when this method asks for it.</summary>
    /// <param name="lease">The use of this hub.</param>
    /// <param name="lastMessage">The message to deliver first, when there is one.</param>
    /// <returns><see langword="true"/> when the caller must start the worker.</returns>
    /// <exception cref="InvalidOperationException">Another subscriber uses the topic filter with different options.</exception>
    internal bool Add(TopicLease lease, out MqttApplicationMessageReceivedEventArgs? lastMessage)
    {
        if (_leases.Length > 0 && !_leases[0].Request.IsCompatibleWith(lease.Request))
        {
            throw new InvalidOperationException(
                $"The topic filter '{topic}' is already subscribed on this client with other NoLocal, RetainAsPublished, RetainHandling or subscription identifier options.");
        }

        _leases = [.. _leases, lease];
        lastMessage = _lastMessageTime > lease.Subscriber.ListeningSince ? _lastMessage : null;
        _ = _retryNow.TrySetResult();
        return TryStart();
    }

    /// <summary>Removes a subscriber.</summary>
    /// <param name="lease">The use of this hub.</param>
    internal void Release(TopicLease lease)
    {
        MqttApplicationMessageReceivedEventArgs? lastMessage;
        var mustRun = false;
        lock (gate)
        {
            var remaining = Array.FindAll(_leases, other => !ReferenceEquals(other, lease));
            if (remaining.Length == _leases.Length)
            {
                return;
            }

            _leases = remaining;
            if (remaining.Length == 0)
            {
                EndSubscription();
                mustRun = TryStart();
            }

            lastMessage = _lastMessage;
        }

        if (lastMessage is not null)
        {
            lease.Subscriber.OnReleased(lastMessage);
        }

        if (mustRun)
        {
            _ = RunAsync();
        }
    }

    /// <summary>Brings the broker subscription in line with the subscribers.</summary>
    /// <returns>A task that completes when nothing is left to do.</returns>
    internal async Task RunAsync()
    {
        for (var step = GetNextStep(out var attempt); step != Step.Idle; step = GetNextStep(out attempt))
        {
            switch (step)
            {
                case Step.Subscribe:
                {
                    await SubscribeAsync(attempt!).ConfigureAwait(false);
                    break;
                }

                case Step.Unsubscribe:
                {
                    await UnsubscribeAsync().ConfigureAwait(false);
                    break;
                }

                case Step.Wait:
                {
                    await schedule.WaitAsync(_failures, _retryNow.Task).ConfigureAwait(false);
                    break;
                }

                default:
                {
                    _attachment?.Dispose();
                    return;
                }
            }
        }
    }

    /// <summary>Chooses the next action of the worker.</summary>
    /// <param name="attempt">The request to send, when the action is <see cref="Step.Subscribe"/>.</param>
    /// <returns>The action. The worker has ended when it is <see cref="Step.Idle"/> or <see cref="Step.Close"/>.</returns>
    private Step GetNextStep(out SubscribeAttempt? attempt)
    {
        lock (gate)
        {
            attempt = null;
            if (_unsubscribePending)
            {
                _unsubscribePending = false;
                return Step.Unsubscribe;
            }

            if (_leases.Length == 0)
            {
                _running = false;
                onClosed(topic);
                return Step.Close;
            }

            var qos = GetHighestQualityOfService();
            if (IsGranted(qos))
            {
                _running = false;
                return Step.Idle;
            }

            if (_failures > 0 && !_waited)
            {
                _waited = true;
                _retryNow = new(TaskCreationOptions.RunContinuationsAsynchronously);
                return Step.Wait;
            }

            _waited = false;
            _requested = true;
            attempt = new(_leases[0].Request.WithQualityOfService(qos));
            _attempt = attempt;
            return Step.Subscribe;
        }
    }

    /// <summary>Sends a SUBSCRIBE request and records its result.</summary>
    /// <param name="attempt">The request to send.</param>
    /// <returns>A task that completes with the request.</returns>
    private async Task SubscribeAsync(SubscribeAttempt attempt)
    {
        using var lifetime = attempt;
        try
        {
            _attachment ??= client.Attach(OnMessage, OnConnected);
            await client.SubscribeAsync(attempt.Request, schedule.TimeProvider, attempt.CancellationToken).ConfigureAwait(false);
            OnGranted(attempt);
        }
        catch (Exception exception)
        {
            OnFailed(attempt, exception);
        }
    }

    /// <summary>Sends an UNSUBSCRIBE request. A failure has no effect on the hub, because nobody listens any more.</summary>
    /// <returns>A task that completes with the request.</returns>
    private async Task UnsubscribeAsync()
    {
        try
        {
            await client.UnsubscribeAsync(topic).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The subscription to {0} could not be removed: {1}", topic, exception.Message);
        }
    }

    /// <summary>Records an accepted request.</summary>
    /// <param name="attempt">The accepted request.</param>
    private void OnGranted(SubscribeAttempt attempt)
    {
        lock (gate)
        {
            if (!ReferenceEquals(_attempt, attempt))
            {
                return;
            }

            _attempt = null;
            _granted = attempt.Request;
            _failures = 0;
        }
    }

    /// <summary>Records a failed request and informs the subscribers that do not wait for another one.</summary>
    /// <param name="attempt">The failed request.</param>
    /// <param name="error">The failure.</param>
    private void OnFailed(SubscribeAttempt attempt, Exception error)
    {
        TopicLease[] failed;
        lock (gate)
        {
            if (!ReferenceEquals(_attempt, attempt))
            {
                return;
            }

            _attempt = null;
            _failures++;
            _requested = _granted is not null || error is not MqttSubscriptionRejectedException;
            failed = Array.FindAll(_leases, IsAbandoned);
            _leases = Array.FindAll(_leases, lease => !IsAbandoned(lease));
            if (_leases.Length == 0)
            {
                EndSubscription();
            }
        }

        foreach (var lease in failed)
        {
            NotifyFailure(lease.Subscriber, error);
        }
    }

    /// <summary>Informs a subscriber about a failure without letting the subscriber stop the worker.</summary>
    /// <param name="subscriber">The subscriber.</param>
    /// <param name="error">The failure.</param>
    private void NotifyFailure(ITopicSubscriber subscriber, Exception error)
    {
        try
        {
            subscriber.OnFailure(error);
        }
        catch (Exception exception)
        {
            Trace.TraceError("An observer of {0} failed to handle a subscription error: {1}", topic, exception);
        }
    }

    /// <summary>Forwards a received message when it matches the topic filter.</summary>
    /// <param name="message">The received message.</param>
    private void OnMessage(MqttApplicationMessageReceivedEventArgs message)
    {
        if (!TopicMatching.IsMatch(message.ApplicationMessage.Topic, _filter))
        {
            return;
        }

        TopicLease[] leases;
        long arrivalTime;
        lock (gate)
        {
            leases = _leases;
            arrivalTime = clock.GetArrivalTime(message);
            _lastMessage = leases.Length > 0 ? message : null;
            _lastMessageTime = arrivalTime;
        }

        foreach (var lease in leases)
        {
            if (arrivalTime > lease.Subscriber.ListeningSince)
            {
                lease.Subscriber.OnMessage(message);
            }
        }
    }

    /// <summary>Restores the broker subscription after a new connection.</summary>
    /// <param name="isSessionPresent">Whether the broker kept the subscriptions of the previous connection.</param>
    private void OnConnected(bool isSessionPresent)
    {
        lock (gate)
        {
            if (!isSessionPresent)
            {
                CancelAttempt();
                _granted = null;
                _requested = false;
                _unsubscribePending = false;
            }

            _failures = 0;
            _ = _retryNow.TrySetResult();
            if (_leases.Length == 0 || !TryStart())
            {
                return;
            }
        }

        _ = RunAsync();
    }

    /// <summary>Clears the subscription state after the last subscriber left. The caller holds the lock.</summary>
    private void EndSubscription()
    {
        CancelAttempt();
        _unsubscribePending = _requested;
        _requested = false;
        _granted = null;
        _lastMessage = null;
        _failures = 0;
        _ = _retryNow.TrySetResult();
    }

    /// <summary>Cancels the request in flight and ignores its result. The caller holds the lock.</summary>
    private void CancelAttempt()
    {
        _attempt?.Cancel();
        _attempt = null;
    }

    /// <summary>Marks the worker as active. The caller holds the lock.</summary>
    /// <returns><see langword="true"/> when the worker was not active before.</returns>
    private bool TryStart()
    {
        var isIdle = !_running;
        _running = true;
        return isIdle;
    }

    /// <summary>Gets the highest quality of service that a subscriber asks for. The caller holds the lock.</summary>
    /// <returns>The quality of service.</returns>
    private MqttQualityOfServiceLevel GetHighestQualityOfService()
    {
        var highest = MqttQualityOfServiceLevel.AtMostOnce;
        foreach (var lease in _leases)
        {
            var qos = lease.Request.Filter.QualityOfServiceLevel;
            highest = qos > highest ? qos : highest;
        }

        return highest;
    }

    /// <summary>Determines whether the broker subscription covers a quality of service. The caller holds the lock.</summary>
    /// <param name="qos">The quality of service.</param>
    /// <returns><see langword="true"/> when no further request is needed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsGranted(MqttQualityOfServiceLevel qos) => _granted is not null && _granted.Filter.QualityOfServiceLevel >= qos;

    /// <summary>Determines whether a failed request ends a use of this hub. The caller holds the lock.</summary>
    /// <param name="lease">The use of this hub.</param>
    /// <returns><see langword="true"/> when the subscriber does not retry and depends on the failed request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsAbandoned(TopicLease lease) =>
        !lease.Subscriber.RetryOnError && !IsGranted(lease.Request.Filter.QualityOfServiceLevel);

    /// <summary>Represents one SUBSCRIBE request in flight.</summary>
    /// <param name="request">The request.</param>
    private sealed class SubscribeAttempt(TopicSubscriptionRequest request) : IDisposable
    {
        /// <summary>Cancels the request.</summary>
        private readonly CancellationTokenSource _cancellation = new();

        /// <summary>Gets the request.</summary>
        internal TopicSubscriptionRequest Request { get; } = request;

        /// <summary>Gets the token that cancels the request.</summary>
        internal CancellationToken CancellationToken => _cancellation.Token;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => _cancellation.Dispose();

        /// <summary>Cancels the request without running its continuations on the calling thread.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Cancel() => _ = _cancellation.CancelAsync();
    }
}
