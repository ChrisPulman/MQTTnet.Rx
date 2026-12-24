// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Holds the topic hubs of one client.</summary>
/// <param name="client">The client operations.</param>
internal sealed class TopicHubRegistry(ITopicSubscriptionClient client)
{
    /// <summary>Holds the registries of the MQTT clients, for as long as each client is alive.</summary>
    private static readonly ConditionalWeakTable<IMqttClient, TopicHubRegistry> RawClients = [];

    /// <summary>Holds the registries of the resilient clients, for as long as each client is alive.</summary>
    private static readonly ConditionalWeakTable<IResilientMqttClient, TopicHubRegistry> ResilientClients = [];

    /// <summary>Guards the hubs and their state.</summary>
    private readonly Lock _gate = new();

    /// <summary>Gives the messages their arrival times.</summary>
    private readonly MessageArrivalClock _clock = new();

    /// <summary>Stores the active hubs by topic filter.</summary>
    private readonly Dictionary<string, TopicHub> _hubs = [with(StringComparer.Ordinal)];

    /// <summary>Gets the registry of an MQTT client.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <returns>The registry.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static TopicHubRegistry For(IMqttClient client) =>
        RawClients.GetValue(client, static key => new(new RawTopicSubscriptionClient(key)));

    /// <summary>Gets the registry of a resilient MQTT client.</summary>
    /// <param name="client">The resilient MQTT client.</param>
    /// <returns>The registry.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static TopicHubRegistry For(IResilientMqttClient client) =>
        ResilientClients.GetValue(client, static key => new(new ResilientTopicSubscriptionClient(key)));

    /// <summary>Starts to deliver the messages of a topic filter to a subscriber.</summary>
    /// <param name="request">The requested topic filter.</param>
    /// <param name="subscriber">The receiver of the messages.</param>
    /// <param name="schedule">The delays between failed subscription requests.</param>
    /// <param name="lastMessage">The message that the subscriber must handle first, when there is one.</param>
    /// <returns>The use of the topic, which ends when it is disposed.</returns>
    /// <exception cref="InvalidOperationException">Another subscriber uses the topic filter with different options.</exception>
    internal IDisposable Acquire(
        TopicSubscriptionRequest request,
        ITopicSubscriber subscriber,
        RetrySchedule schedule,
        out MqttApplicationMessageReceivedEventArgs? lastMessage)
    {
        var topic = request.Filter.Topic;
        TopicHub hub;
        TopicLease lease;
        lock (_gate)
        {
            ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(_hubs, topic, out _);
            slot ??= new(topic, client, schedule, _gate, _clock, closed => _hubs.Remove(closed));
            hub = slot;

            lease = new(hub, request, subscriber);
            if (!hub.Add(lease, out lastMessage))
            {
                return lease;
            }
        }

        _ = hub.RunAsync();
        return lease;
    }
}
