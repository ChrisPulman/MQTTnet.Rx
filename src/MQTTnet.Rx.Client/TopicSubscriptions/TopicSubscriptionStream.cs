// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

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
        RetrySchedule schedule) => Create(clients, requests, retryOnError, schedule, TopicHubRegistry.For);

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
        RetrySchedule schedule) => Create(clients, requests, retryOnError, schedule, TopicHubRegistry.For);

    /// <summary>Creates the message sequence of clients.</summary>
    /// <typeparam name="TClient">The client type.</typeparam>
    /// <param name="clients">The client sequence.</param>
    /// <param name="requests">The requested topic filters.</param>
    /// <param name="retryOnError">Whether failures are retried instead of forwarded.</param>
    /// <param name="schedule">The delays between attempts.</param>
    /// <param name="getRegistry">Gets the topic hubs of a client.</param>
    /// <returns>The messages, shared between all observers.</returns>
    private static IObservable<MqttApplicationMessageReceivedEventArgs> Create<TClient>(
        IObservable<TClient> clients,
        IReadOnlyList<TopicSubscriptionRequest> requests,
        bool retryOnError,
        RetrySchedule schedule,
        Func<TClient, TopicHubRegistry> getRegistry)
        where TClient : class
    {
        ArgumentNullException.ThrowIfNull(clients);
        return requests.Count == 0
            ? Signal.Empty<MqttApplicationMessageReceivedEventArgs>()
            : Signal
                .Create<MqttApplicationMessageReceivedEventArgs>(observer =>
                {
                    var pipeline = new TopicSubscriptionPipeline<TClient>(requests, retryOnError, schedule, getRegistry, observer);
                    pipeline.Start(clients);
                    return pipeline;
                })
                .Publish()
                .RefCount();
    }
}
