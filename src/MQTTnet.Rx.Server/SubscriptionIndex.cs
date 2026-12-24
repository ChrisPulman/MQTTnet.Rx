// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.InteropServices;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Records the subscriptions of every session from broker events.</summary>
/// <remarks>
/// The broker replaces a session without an event when a client reconnects with a clean start. The items dictionary of a
/// session identifies it, because each session has its own instance.
/// The broker reports the end of an unsubscription even when it refused it, so the decision is read from the request.
/// </remarks>
internal sealed class SubscriptionIndex
{
    /// <summary>The known sessions by client identifier.</summary>
    private readonly Dictionary<string, SessionEntry> _sessions = [];

    /// <summary>Records that a client uses a session.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="items">The items of the session.</param>
    /// <returns><see langword="true"/> when subscriptions of a replaced session were removed.</returns>
    internal bool Connect(string clientId, IDictionary items)
    {
        _ = _sessions.TryGetValue(clientId, out var previous);
        if (previous is not null && ReferenceEquals(previous.Items, items))
        {
            return false;
        }

        _sessions[clientId] = new(items);
        return previous?.Filters.Count > 0;
    }

    /// <summary>Records a new or changed subscription.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="items">The items of the session.</param>
    /// <param name="filter">The topic filter.</param>
    /// <returns><see langword="true"/> when the subscriptions changed.</returns>
    internal bool Subscribe(string clientId, IDictionary items, MqttTopicFilter filter)
    {
        ref var session = ref CollectionsMarshal.GetValueRefOrAddDefault(_sessions, clientId, out _);
        session ??= new(items);
        if (!ReferenceEquals(session.Items, items))
        {
            return false;
        }

        session.Filters[filter.Topic] = filter;
        return true;
    }

    /// <summary>Records that a client asks to end a subscription.</summary>
    /// <param name="request">The event data, which receives the decision of the broker.</param>
    /// <returns><see langword="false"/>, because the subscriptions did not change yet.</returns>
    internal bool RequestUnsubscription(InterceptingUnsubscriptionEventArgs request)
    {
        if (TryGetCurrent(request.ClientId, request.SessionItems, out var session))
        {
            session.Requests[request.Topic] = request;
        }

        return false;
    }

    /// <summary>Records the end of an unsubscription.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="items">The items of the session.</param>
    /// <param name="topic">The topic of the filter.</param>
    /// <returns><see langword="true"/> when the subscriptions changed.</returns>
    internal bool Unsubscribe(string clientId, IDictionary items, string topic)
    {
        if (!TryGetCurrent(clientId, items, out var session))
        {
            return false;
        }

        _ = session.Requests.Remove(topic, out var request);
        return IsAccepted(request) && session.Filters.Remove(topic);
    }

    /// <summary>Records a deleted session.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="items">The items of the session.</param>
    /// <returns><see langword="true"/> when the subscriptions changed.</returns>
    internal bool Delete(string clientId, IDictionary items)
    {
        if (!TryGetCurrent(clientId, items, out var session))
        {
            return false;
        }

        _ = _sessions.Remove(clientId);
        return session.Filters.Count > 0;
    }

    /// <summary>Forgets every session.</summary>
    /// <returns><see langword="true"/>, because the broker stopped.</returns>
    internal bool Clear()
    {
        _sessions.Clear();
        return true;
    }

    /// <summary>Copies the subscriptions of every session that has any.</summary>
    /// <returns>The topic filters by client identifier.</returns>
    internal IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>> ToSnapshot()
    {
        var snapshot = new Dictionary<string, IReadOnlyList<MqttTopicFilter>>(_sessions.Count);
        foreach (var (clientId, session) in _sessions)
        {
            if (session.Filters.Count > 0)
            {
                snapshot.Add(clientId, [.. session.Filters.Values]);
            }
        }

        return snapshot;
    }

    /// <summary>Determines whether the broker ended a subscription.</summary>
    /// <param name="request">The request, or <see langword="null"/> when it was not observed.</param>
    /// <returns><see langword="true"/> when no handler refused the request.</returns>
    private static bool IsAccepted(InterceptingUnsubscriptionEventArgs? request) => request is null
        or { ProcessUnsubscription: true, Response.ReasonCode: MqttUnsubscribeReasonCode.Success };

    /// <summary>Finds a session that has not been replaced.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="items">The items of the session.</param>
    /// <param name="session">The session.</param>
    /// <returns><see langword="true"/> when the session is known and current.</returns>
    private bool TryGetCurrent(
        string clientId,
        IDictionary items,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out SessionEntry? session) =>
        _sessions.TryGetValue(clientId, out session) && ReferenceEquals(session.Items, items);

    /// <summary>Holds the subscriptions of one session.</summary>
    /// <param name="items">The items dictionary that identifies the session.</param>
    private sealed class SessionEntry(IDictionary items)
    {
        /// <summary>Gets the items dictionary that identifies the session.</summary>
        internal IDictionary Items => items;

        /// <summary>Gets the topic filters by topic.</summary>
        internal Dictionary<string, MqttTopicFilter> Filters { get; } = [];

        /// <summary>Gets the pending requests to end a subscription by topic.</summary>
        internal Dictionary<string, InterceptingUnsubscriptionEventArgs> Requests { get; } = [];
    }
}
