// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Exceptions;
using MQTTnet.Packets;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Contains the subscription synchronization of the resilient MQTT client.</summary>
internal sealed partial class ResilientMqttClient
{
    /// <summary>The time of the last failed synchronization.</summary>
    private long _subscriptionFailureTimestamp;

    /// <summary>Requests subscriptions and sends them as soon as the client is connected.</summary>
    /// <param name="topicFilters">The topic filters.</param>
    /// <returns>A completed task.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="topicFilters"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    public Task SubscribeAsync(IEnumerable<MqttTopicFilter> topicFilters)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(topicFilters);
        return AddSubscriptions(topicFilters, 0, null);
    }

    /// <summary>Requests subscriptions with a subscription identifier and user properties.</summary>
    /// <param name="options">The subscription options. They are sent again when a new session starts.</param>
    /// <param name="cancellationToken">Cancels the request before it is stored.</param>
    /// <returns>A completed task.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    public Task SubscribeAsync(MqttClientSubscribeOptions options, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(options);
        return cancellationToken.IsCancellationRequested
            ? Task.FromCanceled(cancellationToken)
            : AddSubscriptions(options.TopicFilters, options.SubscriptionIdentifier, options.UserProperties);
    }

    /// <summary>Requests the removal of subscriptions and sends it as soon as the client is connected.</summary>
    /// <param name="topics">The topic filters to remove.</param>
    /// <returns>A completed task.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="topics"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    public Task UnsubscribeAsync(IEnumerable<string> topics)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(topics);
        return AddUnsubscriptions(topics, null);
    }

    /// <summary>Requests the removal of subscriptions with user properties.</summary>
    /// <param name="options">The unsubscribe options.</param>
    /// <param name="cancellationToken">Cancels the request before it is stored.</param>
    /// <returns>A completed task.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    public Task UnsubscribeAsync(MqttClientUnsubscribeOptions options, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(options);
        return cancellationToken.IsCancellationRequested
            ? Task.FromCanceled(cancellationToken)
            : AddUnsubscriptions(options.TopicFilters, options.UserProperties);
    }

    /// <summary>Restores the subscriptions of the previous session in a new one.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes after all filters were sent. Failures are reported to the observers.</returns>
    internal async Task PublishReconnectSubscriptionsAsync(CancellationToken cancellationToken)
    {
        _logger.Info("Publishing subscriptions at reconnect");
        var subscriptions = _subscriptions.GetActive();
        if (subscriptions.Count == 0)
        {
            return;
        }

        try
        {
            await PublishInBatchesAsync(subscriptions, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await HandleSubscriptionExceptionAsync(exception, GetTopicFilters(subscriptions), null).ConfigureAwait(false);
        }
    }

    /// <summary>Sends subscription changes as they arrive.</summary>
    /// <param name="timeout">The time after which the method returns.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes after the timeout.</returns>
    internal async Task PublishSubscriptionsAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var start = TimeProvider.System.GetTimestamp();
        while (await _subscriptions.WaitAsync(GetRemainingTime(timeout, TimeProvider.System.GetElapsedTime(start)), cancellationToken).ConfigureAwait(false))
        {
            await PublishPendingSubscriptionsAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Handles an exception raised while synchronizing subscriptions.</summary>
    /// <param name="exception">The exception that was thrown during synchronization.</param>
    /// <param name="addedSubscriptions">The subscriptions that were added, if any.</param>
    /// <param name="removedSubscriptions">The subscriptions that were removed, if any.</param>
    /// <returns>A task that represents the asynchronous notification operation.</returns>
    internal async Task HandleSubscriptionExceptionAsync(
        Exception exception,
        List<MqttTopicFilter>? addedSubscriptions,
        List<string>? removedSubscriptions)
    {
        _logger.Warning(exception, "Synchronizing subscriptions failed.");
        var eventArgs = new ResilientProcessFailedEventArgs(exception, addedSubscriptions, removedSubscriptions);
        await RaiseAsync(SynchronizingSubscriptionsFailedEvent, _synchronizingSubscriptionsFailedEvent, eventArgs, true)
            .ConfigureAwait(false);
    }

    /// <summary>Determines whether the client cannot send a packet with the negotiated protocol version.</summary>
    /// <param name="exception">The failure.</param>
    /// <returns><see langword="true"/> when another attempt is useless.</returns>
    private static bool IsUnsupported(Exception exception) => exception is NotSupportedException or ArgumentException;

    /// <summary>Determines whether a failure repeats with every attempt because the client cannot send the packet.</summary>
    /// <param name="exception">The failure.</param>
    /// <param name="changes">The changes of the packet.</param>
    /// <returns><see langword="true"/> when another attempt is useless.</returns>
    private static bool IsPermanentFailure(Exception exception, List<SubscriptionChange> changes) =>
        IsUnsupported(exception) || (exception is MqttProtocolViolationException && !OutboundPacketCheck.IsSendable(changes));

    /// <summary>Gets the topic filters of subscriptions.</summary>
    /// <param name="subscriptions">The subscriptions.</param>
    /// <returns>The topic filters.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static List<MqttTopicFilter> GetTopicFilters(List<SubscriptionChange> subscriptions) =>
        subscriptions.ConvertAll(static subscription => subscription.Filter!);

    /// <summary>Gets the topics of changes.</summary>
    /// <param name="changes">The changes.</param>
    /// <returns>The topics.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static List<string> GetTopics(List<SubscriptionChange> changes) => changes.ConvertAll(static change => change.Topic);

    /// <summary>Validates and stores subscriptions.</summary>
    /// <param name="topicFilters">The topic filters.</param>
    /// <param name="subscriptionIdentifier">The subscription identifier, or 0 for none.</param>
    /// <param name="userProperties">The user properties of the packet.</param>
    /// <returns>A completed task.</returns>
    private Task AddSubscriptions(IEnumerable<MqttTopicFilter> topicFilters, uint subscriptionIdentifier, List<MqttUserProperty>? userProperties)
    {
        List<SubscriptionChange> changes = [];
        foreach (var topicFilter in topicFilters)
        {
            MqttTopicValidator.ThrowIfInvalidSubscribe(topicFilter.Topic);
            changes.Add(new(topicFilter.Topic, topicFilter, subscriptionIdentifier, userProperties));
        }

        _subscriptions.Add(changes);
        return Task.CompletedTask;
    }

    /// <summary>Stores unsubscriptions.</summary>
    /// <param name="topics">The topic filters to remove.</param>
    /// <param name="userProperties">The user properties of the packet.</param>
    /// <returns>A completed task.</returns>
    private Task AddUnsubscriptions(IEnumerable<string> topics, List<MqttUserProperty>? userProperties)
    {
        List<SubscriptionChange> changes = [];
        foreach (var topic in topics)
        {
            changes.Add(new(topic, null, 0, userProperties));
        }

        _subscriptions.Add(changes);
        return Task.CompletedTask;
    }

    /// <summary>Determines whether failed changes should be sent again.</summary>
    /// <param name="options">The client options.</param>
    /// <returns><see langword="true"/> when the retry delay has passed.</returns>
    private bool IsSubscriptionRetryDue(ResilientMqttClientOptions options) =>
        _subscriptions.HasFailedChanges
        && options.TimeProvider.GetElapsedTime(_subscriptionFailureTimestamp) >= options.AutoReconnectDelay;

    /// <summary>Sends all pending changes.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes after the changes were sent or kept for a retry.</returns>
    private async Task PublishPendingSubscriptionsAsync(CancellationToken cancellationToken)
    {
        var changes = _subscriptions.TakePending();
        if (changes.IsEmpty)
        {
            return;
        }

        _logger.Verbose(
            "Publishing {0} added and {1} removed subscriptions",
            changes.Subscriptions.Count,
            changes.Unsubscriptions.Count);
        await PublishInBatchesAsync(changes.Subscriptions, cancellationToken).ConfigureAwait(false);
        await PublishInBatchesAsync(changes.Unsubscriptions, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Restores all subscriptions in a new session, including the pending changes.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes after the changes were sent or kept for a retry.</returns>
    private async Task RestoreSubscriptionsAsync(CancellationToken cancellationToken)
    {
        var changes = _subscriptions.TakePending();
        await PublishReconnectSubscriptionsAsync(cancellationToken).ConfigureAwait(false);
        if (changes.Unsubscriptions.Count > 0)
        {
            await PublishInBatchesAsync(changes.Unsubscriptions, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Sends changes in packets of the configured size and reports each result.</summary>
    /// <param name="changes">The changes, which are either all subscriptions or all unsubscriptions.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes after all packets were sent.</returns>
    /// <remarks>The observers always get a final result, which is empty when the last packet was full.</remarks>
    private async Task PublishInBatchesAsync(List<SubscriptionChange> changes, CancellationToken cancellationToken)
    {
        var maximumCount = Options!.MaxTopicFiltersInSubscribeUnsubscribePackets;
        List<SubscriptionChange> batch = [];
        foreach (var change in changes)
        {
            if (batch.Count > 0 && (batch.Count == maximumCount || !batch[0].HasSamePacketProperties(change)))
            {
                await ReportSubscriptionResultsAsync(await SendChangesAsync(batch, cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
                batch = [];
            }

            batch.Add(change);
        }

        await ReportSubscriptionResultsAsync(await SendChangesAsync(batch, cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
        if (batch.Count == maximumCount)
        {
            await ReportSubscriptionResultsAsync(new([], [])).ConfigureAwait(false);
        }
    }

    /// <summary>Sends one packet of changes and handles its failure.</summary>
    /// <param name="changes">The changes of the packet.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The received results.</returns>
    private async Task<SendSubscriptionResults> SendChangesAsync(List<SubscriptionChange> changes, CancellationToken cancellationToken)
    {
        SendSubscriptionResults results = new([], []);
        try
        {
            if (changes.Count > 0)
            {
                await SendPacketAsync(changes, results, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (changes.Count > 1 && IsPermanentFailure(exception, changes))
        {
            // One filter makes the whole packet invalid. Separate packets keep the other filters working.
            foreach (var change in changes)
            {
                var result = await SendChangesAsync([change], cancellationToken).ConfigureAwait(false);
                results.SubscribeResults.AddRange(result.SubscribeResults);
                results.UnsubscribeResults.AddRange(result.UnsubscribeResults);
            }
        }
        catch (Exception exception)
        {
            if (IsPermanentFailure(exception, changes))
            {
                _subscriptions.Forget(changes[0]);
            }
            else
            {
                _subscriptionFailureTimestamp = Options!.TimeProvider.GetTimestamp();
                _subscriptions.Retry(changes);
            }

            await (changes[0].Filter is null
                ? HandleSubscriptionExceptionAsync(exception, null, GetTopics(changes))
                : HandleSubscriptionExceptionAsync(exception, GetTopicFilters(changes), null)).ConfigureAwait(false);
        }

        return results;
    }

    /// <summary>Sends one SUBSCRIBE or UNSUBSCRIBE packet.</summary>
    /// <param name="changes">The changes of the packet.</param>
    /// <param name="results">Receives the answer of the server.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the server answered.</returns>
    private async Task SendPacketAsync(List<SubscriptionChange> changes, SendSubscriptionResults results, CancellationToken cancellationToken)
    {
        using var timeout = NewTimeoutToken(cancellationToken);

        // Packet inspectors of the underlying client run inside these calls.
        using var scope = EnterCallback();
        var first = changes[0];
        if (first.Filter is null)
        {
            var unsubscribeOptions = new MqttClientUnsubscribeOptions { TopicFilters = GetTopics(changes), UserProperties = first.UserProperties };
            var unsubscribing = InternalClient.UnsubscribeAsync(unsubscribeOptions, timeout.Token);
            scope.MarkAwaited();
            results.UnsubscribeResults.Add(await unsubscribing.ConfigureAwait(false));
            return;
        }

        var filters = GetTopicFilters(changes);
        var identifier = first.SubscriptionIdentifier;
        var subscribeOptions = new MqttClientSubscribeOptions { TopicFilters = filters, SubscriptionIdentifier = identifier, UserProperties = first.UserProperties };
        var subscribing = InternalClient.SubscribeAsync(subscribeOptions, timeout.Token);
        scope.MarkAwaited();
        results.SubscribeResults.Add(await subscribing.ConfigureAwait(false));
    }

    /// <summary>Reports the results of one packet and the filters that the server refused.</summary>
    /// <param name="results">The results.</param>
    /// <returns>A task that completes after the observers were notified.</returns>
    private async Task ReportSubscriptionResultsAsync(SendSubscriptionResults results)
    {
        var eventArgs = new SubscriptionsChangedEventArgs(results.SubscribeResults, results.UnsubscribeResults);
        await RaiseAsync(SubscriptionsChangedEvent, _subscriptionsChangedEvent, eventArgs, true).ConfigureAwait(false);

        foreach (var result in results.SubscribeResults)
        {
            var refusedFilters = SubscriptionRefusals.GetRefusedFilters(result);
            if (refusedFilters.Count > 0)
            {
                await HandleSubscriptionExceptionAsync(new MqttSubscriptionRejectedException(result), refusedFilters, null).ConfigureAwait(false);
            }
        }

        foreach (var result in results.UnsubscribeResults)
        {
            var refusedTopics = SubscriptionRefusals.GetRefusedTopics(result);
            if (refusedTopics.Count == 0)
            {
                continue;
            }

            var exception = new MqttCommunicationException($"The broker refused to unsubscribe from '{string.Join("', '", refusedTopics)}'.");
            await HandleSubscriptionExceptionAsync(exception, null, refusedTopics).ConfigureAwait(false);
        }
    }
}
