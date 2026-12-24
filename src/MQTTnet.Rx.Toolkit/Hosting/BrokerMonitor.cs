// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.SystemTopics;
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>
/// Observes the embedded broker from its start and changes its state on request. It does no work for a message that is delivered normally.
/// </summary>
internal sealed class BrokerMonitor : IDisposable
{
    /// <summary>Identifies the user name in the items of a session.</summary>
    private static readonly object UserNameKey = new();

    /// <summary>Stores the problems.</summary>
    private readonly BrokerIncidentLog _incidents;

    /// <summary>Adds up the traffic.</summary>
    private readonly BrokerTrafficMeter _meter = new();

    /// <summary>The observed broker.</summary>
    private readonly MqttServer _server;

    /// <summary>Stores the event subscriptions.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Supplies the timestamps.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Stores the subscriptions of every client.</summary>
    private volatile IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>> _filters = new Dictionary<string, IReadOnlyList<MqttTopicFilter>>();

    /// <summary>Initializes a new instance of the <see cref="BrokerMonitor"/> class.</summary>
    /// <param name="server">The broker, which has not been started and already has its access rules.</param>
    /// <param name="timeProvider">The clock used for timestamps.</param>
    internal BrokerMonitor(MqttServer server, TimeProvider timeProvider)
    {
        _server = server;
        _timeProvider = timeProvider;
        _incidents = new(timeProvider);
        server.ClientConnectedAsync += OnConnectedAsync;
        _subscriptions.Add(server.SubscriptionsChanges().SubscribePrimitives(filters => _filters = filters));
        _subscriptions.Add(server.ValidatingConnection().SubscribePrimitives(OnValidating));
        _subscriptions.Add(server.ClientDisconnected().SubscribePrimitives(OnDisconnected));
        _subscriptions.Add(server.ApplicationMessageEnqueuedOrDropped().SubscribePrimitives(OnEnqueuedOrDropped));
        _subscriptions.Add(server.QueuedApplicationMessageOverwritten().SubscribePrimitives(args =>
            _incidents.Report(BrokerIncidentKind.MessageDropped, args.ReceiverClientId, ((MqttPublishPacket)args.Packet).Topic)));
        _subscriptions.Add(server.ApplicationMessageNotConsumed().SubscribePrimitives(OnNotConsumed));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.ClientConnectedAsync -= OnConnectedAsync;
        _subscriptions.Dispose();
    }

    /// <summary>Reads the load.</summary>
    /// <returns>The load. The counts are zero while the broker is not running.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal async Task<BrokerStatistics> ReadStatisticsAsync() =>
        Summarize(_meter.Connections, await ReadStateAsync().ConfigureAwait(false), _incidents.Capture().Totals);

    /// <summary>Reads everything the monitor shows.</summary>
    /// <param name="filter">The text that a client, a user name, an address, a topic or a topic filter must contain.</param>
    /// <returns>The state of the broker.</returns>
    internal async Task<BrokerSnapshot> CaptureAsync(string filter)
    {
        var known = _meter.Connections;
        var state = await ReadStateAsync().ConfigureAwait(false);
        var (incidents, totals, unlisted) = _incidents.Capture();
        var filters = _filters;
        return new(
            Summarize(known, state, totals),
            BrokerPage<BrokerClientInfo>.Create(
                Describe(state.Clients),
                client => Matches(client.ClientId) || Matches(client.UserName) || Matches(client.Address),
                static client => client),
            BrokerPage<BrokerSessionInfo>.Create(
                Sort(state.Sessions, static session => session.Id),
                session => Matches(session.Id),
                session => Describe(session, filters)),
            BrokerPage<BrokerSubscriptionInfo>.Create(
                Flatten(filters),
                subscription => Matches(subscription.ClientId) || Matches(subscription.TopicFilter),
                static subscription => subscription),
            BrokerPage<BrokerRetainedMessageInfo>.Create(
                Sort(state.RetainedMessages, static message => message.Topic),
                message => Matches(message.Topic),
                static message => new(message.Topic, PayloadPreview.Create(message.Payload), message.Payload.Length, (int)message.QualityOfServiceLevel)),
            BrokerPage<BrokerIncident>.Create(
                incidents,
                incident => Matches(incident.ClientId) || Matches(incident.Detail),
                static incident => incident),
            unlisted);

        bool Matches(string text) => text.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Removes the listed problems.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void ClearIncidents() => _incidents.Clear();

    /// <summary>Closes the connection of a client.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <returns>The asynchronous operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task DisconnectAsync(string clientId) => _server.DisconnectClientAsync(
        clientId,
        new() { ReasonCode = MqttDisconnectReasonCode.AdministrativeAction, ReasonString = "Disconnected by the operator of the broker" });

    /// <summary>Removes a session with its subscriptions and waiting messages, and closes the connection of its client.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <returns>The asynchronous operation.</returns>
    internal async Task DeleteSessionAsync(string clientId)
    {
        var session = await _server.GetSessionAsync(clientId).ConfigureAwait(false);
        await session.DeleteAsync().ConfigureAwait(false);
    }

    /// <summary>Removes one retained message. Subscribers are not informed.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The asynchronous operation.</returns>
    /// <remarks>The broker removes a retained message when it receives an empty payload.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task DeleteRetainedMessageAsync(string topic) => _server.UpdateRetainedMessageAsync(new() { Topic = topic });

    /// <summary>Removes every retained message. Subscribers are not informed.</summary>
    /// <returns>The asynchronous operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task DeleteRetainedMessagesAsync() => _server.DeleteRetainedMessagesAsync();

    /// <summary>Lists the subscriptions of all clients.</summary>
    /// <param name="filters">The topic filters of each client.</param>
    /// <returns>The subscriptions, ordered by client and topic filter.</returns>
    private static BrokerSubscriptionInfo[] Flatten(IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>> filters)
    {
        List<BrokerSubscriptionInfo> subscriptions = [];
        foreach (var (clientId, entries) in filters)
        {
            foreach (var entry in entries)
            {
                subscriptions.Add(new(clientId, entry.Topic, (int)entry.QualityOfServiceLevel, BrokerFormat.DescribeOptions(entry)));
            }
        }

        return Sort(subscriptions, static subscription => $"{subscription.ClientId}\0{subscription.TopicFilter}");
    }

    /// <summary>Describes a session.</summary>
    /// <param name="session">The session.</param>
    /// <param name="filters">The topic filters of each client.</param>
    /// <returns>The entry.</returns>
    private static BrokerSessionInfo Describe(MqttSessionStatus session, IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>> filters)
    {
        var properties = session.Properties();
        return new(
            properties.Id,
            BrokerFormat.DescribeState(properties),
            properties.CreatedTimestamp.ToLocalTime(),
            BrokerFormat.DescribeExpiry(properties.ExpiryInterval),
            properties.PendingApplicationMessagesCount,
            filters.TryGetValue(properties.Id, out var entries) ? entries.Count : 0);
    }

    /// <summary>Describes the connected clients.</summary>
    /// <param name="clients">The clients.</param>
    /// <returns>The entries, ordered by client identifier.</returns>
    private static BrokerClientInfo[] Describe(IList<MqttClientStatus> clients)
    {
        var sorted = Sort(clients, static client => client.Id);
        var entries = new BrokerClientInfo[sorted.Length];
        for (var index = 0; index < sorted.Length; index++)
        {
            var client = sorted[index].Properties();
            entries[index] = new(
                client.Id,
                (string?)client.Session.Items[UserNameKey] ?? string.Empty,
                $"{client.RemoteEndPoint}",
                BrokerFormat.DescribeProtocol(client.ProtocolVersion),
                client.ConnectedTimestamp.ToLocalTime(),
                client.LastPacketReceivedTimestamp.ToLocalTime(),
                client.SentApplicationMessagesCount,
                client.ReceivedApplicationMessagesCount,
                client.BytesSent,
                client.BytesReceived);
        }

        return entries;
    }

    /// <summary>Sorts entries by a text without changing the list.</summary>
    /// <typeparam name="T">The entry type.</typeparam>
    /// <param name="items">The entries.</param>
    /// <param name="getText">Selects the text.</param>
    /// <returns>The sorted entries.</returns>
    private static T[] Sort<T>(IList<T> items, Func<T, string> getText)
    {
        var sorted = new T[items.Count];
        var keys = new string[items.Count];
        for (var index = 0; index < sorted.Length; index++)
        {
            sorted[index] = items[index];
            keys[index] = getText(items[index]);
        }

        Array.Sort(keys, sorted, StringComparer.Ordinal);
        return sorted;
    }

    /// <summary>Remembers a new client and its user name.</summary>
    /// <param name="args">The event data.</param>
    /// <returns>The asynchronous operation.</returns>
    private async Task OnConnectedAsync(ClientConnectedEventArgs args)
    {
        args.SessionItems[UserNameKey] = args.UserName;
        _meter.Add(await _server.GetClientsAsync().ConfigureAwait(false), args.ClientId);
    }

    /// <summary>Reports a client that lost its connection to another client.</summary>
    /// <param name="args">The event data.</param>
    private void OnDisconnected(ClientDisconnectedEventArgs args)
    {
        if (args.DisconnectType == MqttClientDisconnectType.Takeover)
        {
            _incidents.Report(BrokerIncidentKind.ClientReplaced, args.ClientId, $"The previous connection came from {BrokerFormat.DescribeHost(args.RemoteEndPoint)}");
        }
    }

    /// <summary>Reports a discarded message.</summary>
    /// <param name="args">The event data.</param>
    private void OnEnqueuedOrDropped(ApplicationMessageEnqueuedEventArgs args)
    {
        if (args.IsDropped)
        {
            _incidents.Report(BrokerIncidentKind.MessageDropped, args.ReceiverClientId, args.ApplicationMessage.Topic);
        }
    }

    /// <summary>Reports a message without a subscriber.</summary>
    /// <param name="args">The event data.</param>
    private void OnNotConsumed(ApplicationMessageNotConsumedEventArgs args)
    {
        if (args.SenderId != SystemTopicPublisher.SenderId)
        {
            _incidents.Report(BrokerIncidentKind.NoSubscriber, args.SenderId, args.ApplicationMessage.Topic);
        }
    }

    /// <summary>Reports a refused connection.</summary>
    /// <param name="args">The event data after the access rules have been applied.</param>
    private void OnValidating(ValidatingConnectionEventArgs args)
    {
        if (BrokerFormat.DescribeDenial(args) is { } denial)
        {
            _incidents.Report(BrokerIncidentKind.ConnectionDenied, args.ClientId, denial);
        }
    }

    /// <summary>Reads the clients, sessions and retained messages.</summary>
    /// <returns>The state, which is empty while the broker is not running.</returns>
    private async Task<BrokerState> ReadStateAsync()
    {
        try
        {
            return new(
                await _server.GetClientsAsync().ConfigureAwait(false),
                await _server.GetSessionsAsync().ConfigureAwait(false),
                await _server.GetRetainedMessagesAsync().ConfigureAwait(false));
        }
        catch (InvalidOperationException)
        {
            return new([], [], []);
        }
    }

    /// <summary>Counts the entries of the broker.</summary>
    /// <param name="known">The connections known before the state was read.</param>
    /// <param name="state">The state of the broker.</param>
    /// <param name="incidents">The problems since the start.</param>
    /// <returns>The load.</returns>
    private BrokerStatistics Summarize(IReadOnlyList<MqttClientStatus> known, BrokerState state, in BrokerIncidentTotals incidents)
    {
        var subscriptions = 0;
        foreach (var (_, filters) in _filters)
        {
            subscriptions += filters.Count;
        }

        return new(
            _timeProvider.GetLocalNow(),
            state.Clients.Count,
            state.Sessions.Count,
            _meter.MaximumClients,
            subscriptions,
            state.RetainedMessages.Count,
            _meter.Read(known, state.Clients),
            incidents);
    }

    /// <summary>Holds the state of the broker.</summary>
    /// <param name="Clients">The connected clients.</param>
    /// <param name="Sessions">The sessions.</param>
    /// <param name="RetainedMessages">The retained messages.</param>
    private sealed record BrokerState(IList<MqttClientStatus> Clients, IList<MqttSessionStatus> Sessions, IList<MqttApplicationMessage> RetainedMessages);
}
