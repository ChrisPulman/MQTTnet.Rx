// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Stores the active subscriptions and the changes that the broker has not confirmed yet.</summary>
internal sealed class SubscriptionStore : IDisposable
{
    /// <summary>Guards the active and pending subscriptions.</summary>
    private readonly Lock _gate = new();

    /// <summary>The newest unconfirmed change of each topic filter.</summary>
    private readonly Dictionary<string, SubscriptionChange> _pending = [with(StringComparer.Ordinal)];

    /// <summary>The packet properties of the active subscriptions that have any.</summary>
    private readonly Dictionary<string, SubscriptionChange> _properties = [with(StringComparer.Ordinal)];

    /// <summary>Signals a new change.</summary>
    private readonly SemaphoreSlim _changed = new(0);

    /// <summary>Indicates whether a failed change waits for its next attempt.</summary>
    private bool _hasFailedChanges;

    /// <summary>Gets the subscriptions that are restored in a new session.</summary>
    internal Dictionary<string, MqttTopicFilter> Active { get; } = [with(StringComparer.Ordinal)];

    /// <summary>Gets a value indicating whether a failed change waits for its next attempt.</summary>
    internal bool HasFailedChanges
    {
        get
        {
            lock (_gate)
            {
                return _hasFailedChanges;
            }
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _changed.Dispose();

    /// <summary>Adds changes that replace earlier unconfirmed changes of the same topic filters.</summary>
    /// <param name="changes">The changes.</param>
    internal void Add(List<SubscriptionChange> changes)
    {
        lock (_gate)
        {
            foreach (var change in changes)
            {
                _pending[change.Topic] = change;
            }
        }

        _ = _changed.Release();
    }

    /// <summary>Waits for a new change.</summary>
    /// <param name="timeout">The longest wait.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns><see langword="true"/> when a change was added.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) => _changed.WaitAsync(timeout, cancellationToken);

    /// <summary>Takes all unconfirmed changes and applies them to the active subscriptions.</summary>
    /// <returns>The changes.</returns>
    internal PendingSubscriptionChanges TakePending()
    {
        List<SubscriptionChange> subscriptions = [];
        List<SubscriptionChange> unsubscriptions = [];
        lock (_gate)
        {
            foreach (var change in _pending.Values)
            {
                _ = _properties.Remove(change.Topic);
                if (change.Filter is not { } filter)
                {
                    _ = Active.Remove(change.Topic);
                    unsubscriptions.Add(change);
                    continue;
                }

                Active[change.Topic] = filter;
                _properties[change.Topic] = change;
                subscriptions.Add(change);
            }

            _pending.Clear();
            _hasFailedChanges = false;
        }

        return new(subscriptions, unsubscriptions);
    }

    /// <summary>Gets the active subscriptions.</summary>
    /// <returns>The changes that restore the subscriptions.</returns>
    internal List<SubscriptionChange> GetActive()
    {
        lock (_gate)
        {
            List<SubscriptionChange> changes = [];
            foreach (var (topic, filter) in Active)
            {
                changes.Add(_properties.GetValueOrDefault(topic) ?? new(topic, filter, 0, null));
            }

            return changes;
        }
    }

    /// <summary>Keeps failed changes for another attempt unless a newer change exists.</summary>
    /// <param name="changes">The failed changes.</param>
    internal void Retry(List<SubscriptionChange> changes)
    {
        lock (_gate)
        {
            foreach (var change in changes)
            {
                _ = _pending.TryAdd(change.Topic, change);
            }

            _hasFailedChanges = true;
        }
    }

    /// <summary>Forgets a subscription that can never be sent.</summary>
    /// <param name="change">The subscription.</param>
    internal void Forget(SubscriptionChange change)
    {
        lock (_gate)
        {
            _ = Active.Remove(change.Topic);
            _ = _properties.Remove(change.Topic);
        }
    }

    /// <summary>Removes all active subscriptions and unconfirmed changes.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            Active.Clear();
            _properties.Clear();
            _pending.Clear();
            _hasFailedChanges = false;
        }
    }
}
