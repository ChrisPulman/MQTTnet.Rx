// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Creates shared message sequences for topic filters.</summary>
internal static class TopicSubscriptionStream
{
    /// <summary>Gets the topic hubs of an MQTT client.</summary>
    private static readonly Func<IMqttClient, TopicHubRegistry> ClientHubs = TopicHubRegistry.For;

    /// <summary>Gets the topic hubs of a resilient MQTT client.</summary>
    private static readonly Func<IResilientMqttClient, TopicHubRegistry> ResilientClientHubs = TopicHubRegistry.For;

    /// <summary>Creates the message sequence of MQTT clients.</summary>
    /// <param name="clients">The client sequence.</param>
    /// <param name="requests">The requested topic filters.</param>
    /// <param name="retryOnError">Whether failures are retried instead of forwarded.</param>
    /// <param name="schedule">The delays between attempts.</param>
    /// <returns>The messages, shared between all observers.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<MqttApplicationMessageReceivedEventArgs> Create(
        IObservable<IMqttClient> clients,
        IReadOnlyList<TopicSubscriptionRequest> requests,
        bool retryOnError,
        RetrySchedule schedule) => Create(clients, requests, retryOnError, schedule, ClientHubs, false);

    /// <summary>Creates the message sequence of resilient MQTT clients.</summary>
    /// <param name="clients">The client sequence.</param>
    /// <param name="requests">The requested topic filters.</param>
    /// <param name="retryOnError">Whether failures are retried instead of forwarded.</param>
    /// <param name="schedule">The delays between attempts.</param>
    /// <returns>The messages, shared between all observers.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<MqttApplicationMessageReceivedEventArgs> Create(
        IObservable<IResilientMqttClient> clients,
        IReadOnlyList<TopicSubscriptionRequest> requests,
        bool retryOnError,
        RetrySchedule schedule) => Create(clients, requests, retryOnError, schedule, ResilientClientHubs, false);

    /// <summary>Creates a message sequence of MQTT clients that leaves out the messages which arrived before its first observer.</summary>
    /// <param name="clients">The client sequence.</param>
    /// <param name="request">The requested topic filter.</param>
    /// <param name="retryOnError">Whether failures are retried instead of forwarded.</param>
    /// <param name="schedule">The delays between attempts.</param>
    /// <returns>The messages, shared between all observers.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<MqttApplicationMessageReceivedEventArgs> CreateForNewMessages(
        IObservable<IMqttClient> clients,
        TopicSubscriptionRequest request,
        bool retryOnError,
        RetrySchedule schedule) => Create(clients, [request], retryOnError, schedule, ClientHubs, true);

    /// <summary>Creates a message sequence of resilient MQTT clients that leaves out the messages which arrived before its first observer.</summary>
    /// <param name="clients">The client sequence.</param>
    /// <param name="request">The requested topic filter.</param>
    /// <param name="retryOnError">Whether failures are retried instead of forwarded.</param>
    /// <param name="schedule">The delays between attempts.</param>
    /// <returns>The messages, shared between all observers.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<MqttApplicationMessageReceivedEventArgs> CreateForNewMessages(
        IObservable<IResilientMqttClient> clients,
        TopicSubscriptionRequest request,
        bool retryOnError,
        RetrySchedule schedule) => Create(clients, [request], retryOnError, schedule, ResilientClientHubs, true);

    /// <summary>Creates the message sequence of clients.</summary>
    /// <typeparam name="TClient">The client type.</typeparam>
    /// <param name="clients">The client sequence.</param>
    /// <param name="requests">The requested topic filters.</param>
    /// <param name="retryOnError">Whether failures are retried instead of forwarded.</param>
    /// <param name="schedule">The delays between attempts.</param>
    /// <param name="getRegistry">Gets the topic hubs of a client.</param>
    /// <param name="newMessagesOnly">Whether to leave out the messages that arrived before the first observer.</param>
    /// <returns>The messages, shared between all observers.</returns>
    private static IObservable<MqttApplicationMessageReceivedEventArgs> Create<TClient>(
        IObservable<TClient> clients,
        IReadOnlyList<TopicSubscriptionRequest> requests,
        bool retryOnError,
        RetrySchedule schedule,
        Func<TClient, TopicHubRegistry> getRegistry,
        bool newMessagesOnly)
        where TClient : class
    {
        ArgumentNullException.ThrowIfNull(clients);
        return requests.Count == 0
            ? Signal.Empty<MqttApplicationMessageReceivedEventArgs>()
            : Signal
                .Create<MqttApplicationMessageReceivedEventArgs>(observer =>
                {
                    var listeningSince = newMessagesOnly ? Stopwatch.GetTimestamp() : long.MinValue;
                    var pipeline = new TopicSubscriptionPipeline<TClient>(requests, retryOnError, schedule, getRegistry, listeningSince, observer);
                    pipeline.Start(clients);
                    return pipeline;
                })
                .Publish()
                .RefCount();
    }
}
