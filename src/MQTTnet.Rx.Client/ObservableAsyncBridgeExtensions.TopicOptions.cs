// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using ReactiveUI.Primitives.Async;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides asynchronous topic subscriptions with MQTT options.</summary>
public static partial class ObservableAsyncBridgeExtensions
{
    /// <summary>Provides subscription options for asynchronous MQTT client streams.</summary>
    /// <param name="client">The asynchronous MQTT client stream.</param>
    extension(IObservableAsync<IMqttClient> client)
    {
        /// <summary>Subscribes each client to one MQTT topic with a quality of service.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <param name="qos">The highest quality of service at which the broker delivers messages.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, MqttQualityOfServiceLevel qos) =>
            client.ToObservable().SubscribeToTopic(topic, qos).ToSignal();

        /// <summary>Subscribes each client to one topic filter with its MQTT options.</summary>
        /// <param name="topicFilter">The topic filter, which is copied.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException">The filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter) =>
            client.ToObservable().SubscribeToTopic(topicFilter).ToSignal();

        /// <summary>Subscribes each client to one topic filter, optionally retrying source or subscription failures.</summary>
        /// <param name="topicFilter">The topic filter, which is copied.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException">The filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter, bool retryOnError) =>
            client.ToObservable().SubscribeToTopic(topicFilter, retryOnError).ToSignal();

        /// <summary>Subscribes each client to one topic filter that a callback configures.</summary>
        /// <param name="configure">The callback that sets the topic and its options.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException">The filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(Action<MqttTopicFilterBuilder> configure) =>
            client.ToObservable().SubscribeToTopic(configure).ToSignal();

        /// <summary>Subscribes each client to several MQTT topics with one quality of service.</summary>
        /// <param name="qos">The highest quality of service at which the broker delivers messages.</param>
        /// <param name="topics">The MQTT topic filters.</param>
        /// <returns>The merged received-message sequence. A message that matches several filters is emitted once for each.</returns>
        /// <exception cref="ArgumentException">A topic is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttQualityOfServiceLevel qos, params string[] topics) =>
            client.ToObservable().SubscribeToTopics(qos, topics).ToSignal();

        /// <summary>Subscribes each client to several topic filters with their MQTT options.</summary>
        /// <param name="topicFilters">The topic filters, which are copied.</param>
        /// <returns>The merged received-message sequence. A message that matches several filters is emitted once for each.</returns>
        /// <exception cref="ArgumentException">A filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters) =>
            client.ToObservable().SubscribeToTopics(topicFilters).ToSignal();

        /// <summary>Subscribes each client to several topic filters, optionally retrying source or subscription failures.</summary>
        /// <param name="topicFilters">The topic filters, which are copied.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The merged received-message sequence. A message that matches several filters is emitted once for each.</returns>
        /// <exception cref="ArgumentException">A filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters, bool retryOnError) =>
            client.ToObservable().SubscribeToTopics(topicFilters, retryOnError).ToSignal();

        /// <summary>Subscribes each client to the topic filters of MQTT subscribe options.</summary>
        /// <param name="options">The topic filters, with the subscription identifier and user properties of the requests. They are copied.</param>
        /// <returns>The merged received-message sequence. A message that matches several filters is emitted once for each.</returns>
        /// <exception cref="ArgumentException">A filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttClientSubscribeOptions options) =>
            client.ToObservable().SubscribeToTopics(options).ToSignal();

        /// <summary>Subscribes each client to the topic filters of MQTT subscribe options, optionally retrying source or subscription failures.</summary>
        /// <param name="options">The topic filters, with the subscription identifier and user properties of the requests. They are copied.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The merged received-message sequence. A message that matches several filters is emitted once for each.</returns>
        /// <exception cref="ArgumentException">A filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttClientSubscribeOptions options, bool retryOnError) =>
            client.ToObservable().SubscribeToTopics(options, retryOnError).ToSignal();

        /// <summary>Subscribes each client as a member of a group in which the broker sends every message to one member.</summary>
        /// <param name="group">The group name.</param>
        /// <param name="topicFilter">The MQTT topic filter without the shared-subscription prefix.</param>
        /// <param name="qos">The highest quality of service at which the broker delivers messages.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException">The group name or the topic filter is not valid.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToSharedTopic(string group, string topicFilter, MqttQualityOfServiceLevel qos) =>
            client.ToObservable().SubscribeToSharedTopic(group, topicFilter, qos).ToSignal();

        /// <summary>Discovers active topics that match topic filters.</summary>
        /// <param name="topicFilters">The topic filters. Topics below <c>$SYS</c> need a filter of their own, because <c>#</c> does not match them.</param>
        /// <param name="topicExpiry">The inactivity duration before a topic expires, or <see langword="null"/> for one hour.</param>
        /// <param name="timeProvider">The clock used for last-seen and expiry times.</param>
        /// <returns>The active topics and their last-seen times.</returns>
        /// <exception cref="ArgumentException">A filter is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="topicExpiry"/> is less than one second.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(
            IReadOnlyList<string> topicFilters,
            TimeSpan? topicExpiry,
            TimeProvider timeProvider) =>
            client.ToObservable().DiscoverTopics(topicFilters, topicExpiry, timeProvider).ToSignal();
    }

    /// <summary>Provides subscription options for asynchronous resilient MQTT client streams.</summary>
    /// <param name="client">The asynchronous resilient MQTT client stream.</param>
    extension(IObservableAsync<IResilientMqttClient> client)
    {
        /// <summary>Subscribes each client to one MQTT topic with a quality of service.</summary>
        /// <param name="topic">The MQTT topic filter.</param>
        /// <param name="qos">The highest quality of service at which the broker delivers messages.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, MqttQualityOfServiceLevel qos) =>
            client.ToObservable().SubscribeToTopic(topic, qos).ToSignal();

        /// <summary>Subscribes each client to one topic filter with its MQTT options.</summary>
        /// <param name="topicFilter">The topic filter, which is copied.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException">The filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter) =>
            client.ToObservable().SubscribeToTopic(topicFilter).ToSignal();

        /// <summary>Subscribes each client to one topic filter, optionally retrying source or subscription failures.</summary>
        /// <param name="topicFilter">The topic filter, which is copied.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException">The filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter, bool retryOnError) =>
            client.ToObservable().SubscribeToTopic(topicFilter, retryOnError).ToSignal();

        /// <summary>Subscribes each client to one topic filter that a callback configures.</summary>
        /// <param name="configure">The callback that sets the topic and its options.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException">The filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(Action<MqttTopicFilterBuilder> configure) =>
            client.ToObservable().SubscribeToTopic(configure).ToSignal();

        /// <summary>Subscribes each client to several MQTT topics with one quality of service.</summary>
        /// <param name="qos">The highest quality of service at which the broker delivers messages.</param>
        /// <param name="topics">The MQTT topic filters.</param>
        /// <returns>The merged received-message sequence. A message that matches several filters is emitted once for each.</returns>
        /// <exception cref="ArgumentException">A topic is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttQualityOfServiceLevel qos, params string[] topics) =>
            client.ToObservable().SubscribeToTopics(qos, topics).ToSignal();

        /// <summary>Subscribes each client to several topic filters with their MQTT options.</summary>
        /// <param name="topicFilters">The topic filters, which are copied.</param>
        /// <returns>The merged received-message sequence. A message that matches several filters is emitted once for each.</returns>
        /// <exception cref="ArgumentException">A filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters) =>
            client.ToObservable().SubscribeToTopics(topicFilters).ToSignal();

        /// <summary>Subscribes each client to several topic filters, optionally retrying source or subscription failures.</summary>
        /// <param name="topicFilters">The topic filters, which are copied.</param>
        /// <param name="retryOnError">Whether to retry failures instead of forwarding them.</param>
        /// <returns>The merged received-message sequence. A message that matches several filters is emitted once for each.</returns>
        /// <exception cref="ArgumentException">A filter has no topic, or it combines a shared subscription with NoLocal.</exception>
        [OverloadResolutionPriority(-1)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters, bool retryOnError) =>
            client.ToObservable().SubscribeToTopics(topicFilters, retryOnError).ToSignal();

        /// <summary>Subscribes each client as a member of a group in which the broker sends every message to one member.</summary>
        /// <param name="group">The group name.</param>
        /// <param name="topicFilter">The MQTT topic filter without the shared-subscription prefix.</param>
        /// <param name="qos">The highest quality of service at which the broker delivers messages.</param>
        /// <returns>The received-message sequence.</returns>
        /// <exception cref="ArgumentException">The group name or the topic filter is not valid.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToSharedTopic(string group, string topicFilter, MqttQualityOfServiceLevel qos) =>
            client.ToObservable().SubscribeToSharedTopic(group, topicFilter, qos).ToSignal();

        /// <summary>Discovers active topics that match topic filters.</summary>
        /// <param name="topicFilters">The topic filters. Topics below <c>$SYS</c> need a filter of their own, because <c>#</c> does not match them.</param>
        /// <param name="topicExpiry">The inactivity duration before a topic expires, or <see langword="null"/> for one hour.</param>
        /// <param name="timeProvider">The clock used for last-seen and expiry times.</param>
        /// <returns>The active topics and their last-seen times.</returns>
        /// <exception cref="ArgumentException">A filter is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="topicExpiry"/> is less than one second.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(
            IReadOnlyList<string> topicFilters,
            TimeSpan? topicExpiry,
            TimeProvider timeProvider) =>
            client.ToObservable().DiscoverTopics(topicFilters, topicExpiry, timeProvider).ToSignal();
    }
}
