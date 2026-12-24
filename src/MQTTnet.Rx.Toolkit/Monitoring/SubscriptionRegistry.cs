// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.Primitives.Signals;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Lists the subscriptions requested during the current session.</summary>
internal sealed class SubscriptionRegistry : IDisposable
{
    /// <summary>Publishes the list after each change.</summary>
    private readonly SerializedSignal<IReadOnlyList<SubscriptionEntry>> _changes = new(new BehaviorSignal<IReadOnlyList<SubscriptionEntry>>([]));

    /// <summary>Serializes changes to the list.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the current entries. A change replaces the array, so readers need no lock.</summary>
    private volatile SubscriptionEntry[] _entries = [];

    /// <summary>Gets the entries in the order in which they were first requested.</summary>
    public IReadOnlyList<SubscriptionEntry> Entries => _entries;

    /// <summary>Gets the current entries, followed by the complete list after each change of an entry or its state. Message counts do not publish a change.</summary>
    public IObservable<IReadOnlyList<SubscriptionEntry>> Changes => _changes;

    /// <inheritdoc/>
    public void Dispose()
    {
        _changes.OnCompleted();
        _changes.Dispose();
    }

    /// <summary>Stores the broker's answer to a request. A repeated filter replaces the earlier entry.</summary>
    /// <param name="request">The requested options.</param>
    /// <param name="resultCode">The code returned by the broker.</param>
    /// <returns>The stored entry.</returns>
    internal SubscriptionEntry Store(SubscriptionRequest request, MqttClientSubscribeResultCode resultCode)
    {
        var entry = new SubscriptionEntry(request)
        {
            ResultCode = resultCode,
            State = resultCode >= MqttClientSubscribeResultCode.UnspecifiedError ? SubscriptionState.Refused : SubscriptionState.Active,
        };
        lock (_gate)
        {
            var index = Find(request.TopicFilter);
            SubscriptionEntry[] entries = [.. _entries];
            if (index < 0)
            {
                entries = [.. entries, entry];
            }
            else
            {
                entries[index] = entry;
            }

            _entries = entries;
        }

        Publish();
        return entry;
    }

    /// <summary>Removes the entry of a filter.</summary>
    /// <param name="topicFilter">The topic filter.</param>
    internal void Remove(string topicFilter)
    {
        lock (_gate)
        {
            var index = Find(topicFilter);
            if (index < 0)
            {
                return;
            }

            var entries = _entries;
            _entries = [.. entries[..index], .. entries[(index + 1)..]];
        }

        Publish();
    }

    /// <summary>Removes every entry.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            if (_entries.Length == 0)
            {
                return;
            }

            _entries = [];
        }

        Publish();
    }

    /// <summary>Changes the state of the entries that have another state.</summary>
    /// <param name="from">The state to replace.</param>
    /// <param name="to">The new state.</param>
    internal void ChangeState(SubscriptionState from, SubscriptionState to)
    {
        foreach (var entry in _entries)
        {
            if (entry.State == from)
            {
                entry.State = to;
            }
        }

        Publish();
    }

    /// <summary>Counts a received message for every matching filter.</summary>
    /// <param name="topic">The complete topic.</param>
    internal void CountMessage(string topic)
    {
        foreach (var entry in _entries)
        {
            if (TopicMatching.IsMatch(topic, entry.Request.TopicFilter))
            {
                entry.CountMessage();
            }
        }
    }

    /// <summary>Finds the entry of a filter.</summary>
    /// <param name="topicFilter">The topic filter.</param>
    /// <returns>The index, or a negative value when there is none.</returns>
    private int Find(string topicFilter)
    {
        var entries = _entries;
        for (var index = 0; index < entries.Length; index++)
        {
            if (string.Equals(entries[index].Request.TopicFilter, topicFilter, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Publishes the current list.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Publish() => _changes.OnNext(_entries);
}
