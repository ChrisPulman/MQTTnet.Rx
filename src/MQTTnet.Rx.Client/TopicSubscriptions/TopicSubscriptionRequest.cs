// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Describes one topic filter that a pipeline subscribes to.</summary>
/// <param name="Filter">The topic filter and its options.</param>
/// <param name="SubscriptionIdentifier">The MQTT 5 subscription identifier, or 0 for none.</param>
/// <param name="UserProperties">The MQTT 5 user properties of the request, when there are any.</param>
[System.Diagnostics.DebuggerDisplay("TopicSubscriptionRequest: {Filter}")]
internal sealed record TopicSubscriptionRequest(MqttTopicFilter Filter, uint SubscriptionIdentifier, List<MqttUserProperty>? UserProperties)
{
    /// <summary>Creates a request for a topic.</summary>
    /// <param name="topic">The topic filter.</param>
    /// <param name="qos">The requested quality of service.</param>
    /// <returns>The request.</returns>
    /// <exception cref="ArgumentException"><paramref name="topic"/> is empty.</exception>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static TopicSubscriptionRequest Create(string topic, MqttQualityOfServiceLevel qos) =>
        Create(new MqttTopicFilter { Topic = topic, QualityOfServiceLevel = qos, });

    /// <summary>Creates a request for a copy of a topic filter.</summary>
    /// <param name="filter">The topic filter and its options.</param>
    /// <returns>The request.</returns>
    /// <exception cref="ArgumentException">The filter has no topic, or it combines a shared subscription with NoLocal.</exception>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static TopicSubscriptionRequest Create(MqttTopicFilter filter) => Create(filter, 0, null);

    /// <summary>Creates one request for each topic filter.</summary>
    /// <param name="filters">The topic filters and their options.</param>
    /// <returns>The requests.</returns>
    /// <exception cref="ArgumentException">A filter has no topic, or it combines a shared subscription with NoLocal.</exception>
    internal static TopicSubscriptionRequest[] CreateMany(IReadOnlyList<MqttTopicFilter> filters)
    {
        ArgumentNullException.ThrowIfNull(filters);
        var requests = new TopicSubscriptionRequest[filters.Count];
        for (var index = 0; index < requests.Length; index++)
        {
            requests[index] = Create(filters[index]);
        }

        return requests;
    }

    /// <summary>Creates one request for each topic.</summary>
    /// <param name="topics">The topic filters.</param>
    /// <param name="qos">The requested quality of service.</param>
    /// <returns>The requests.</returns>
    /// <exception cref="ArgumentException">A topic is empty.</exception>
    internal static TopicSubscriptionRequest[] CreateMany(IReadOnlyList<string> topics, MqttQualityOfServiceLevel qos)
    {
        ArgumentNullException.ThrowIfNull(topics);
        var requests = new TopicSubscriptionRequest[topics.Count];
        for (var index = 0; index < requests.Length; index++)
        {
            requests[index] = Create(topics[index], qos);
        }

        return requests;
    }

    /// <summary>Creates one request for each topic filter of a SUBSCRIBE packet.</summary>
    /// <param name="options">The subscribe options.</param>
    /// <returns>The requests, which all carry the identifier and the user properties of the options.</returns>
    /// <exception cref="ArgumentException">A filter has no topic, or it combines a shared subscription with NoLocal.</exception>
    internal static TopicSubscriptionRequest[] CreateMany(MqttClientSubscribeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        List<MqttUserProperty>? userProperties = options.UserProperties is null ? null : [.. options.UserProperties];
        var requests = new TopicSubscriptionRequest[options.TopicFilters.Count];
        for (var index = 0; index < requests.Length; index++)
        {
            requests[index] = Create(options.TopicFilters[index], options.SubscriptionIdentifier, userProperties);
        }

        return requests;
    }

    /// <summary>Determines whether one broker subscription can serve this request and another one.</summary>
    /// <param name="other">The other request for the same topic.</param>
    /// <returns><see langword="true"/> when the requests differ at most in quality of service and user properties.</returns>
    internal bool IsCompatibleWith(TopicSubscriptionRequest other) =>
        Filter.NoLocal == other.Filter.NoLocal
        && Filter.RetainAsPublished == other.Filter.RetainAsPublished
        && Filter.RetainHandling == other.Filter.RetainHandling
        && SubscriptionIdentifier == other.SubscriptionIdentifier;

    /// <summary>Creates a request with another quality of service.</summary>
    /// <param name="qos">The requested quality of service.</param>
    /// <returns>The request.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal TopicSubscriptionRequest WithQualityOfService(MqttQualityOfServiceLevel qos) => this with { Filter = Copy(Filter, qos) };

    /// <summary>Creates the options of the SUBSCRIBE packet.</summary>
    /// <returns>The subscribe options.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal MqttClientSubscribeOptions ToOptions() =>
        new() { SubscriptionIdentifier = SubscriptionIdentifier, TopicFilters = [Filter], UserProperties = UserProperties, };

    /// <summary>Creates a request for a copy of a topic filter.</summary>
    /// <param name="filter">The topic filter and its options.</param>
    /// <param name="subscriptionIdentifier">The subscription identifier, or 0 for none.</param>
    /// <param name="userProperties">The user properties, when there are any.</param>
    /// <returns>The request.</returns>
    /// <exception cref="ArgumentException">The filter has no topic, or it combines a shared subscription with NoLocal.</exception>
    private static TopicSubscriptionRequest Create(MqttTopicFilter filter, uint subscriptionIdentifier, List<MqttUserProperty>? userProperties)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentException.ThrowIfNullOrWhiteSpace(filter.Topic, nameof(filter));
        return filter.NoLocal && !ReferenceEquals(TopicMatching.GetTopicFilter(filter.Topic), filter.Topic)
            ? throw new ArgumentException("MQTT 5 does not allow the NoLocal option on a shared subscription.", nameof(filter))
            : new(Copy(filter, filter.QualityOfServiceLevel), subscriptionIdentifier, userProperties);
    }

    /// <summary>Copies a topic filter.</summary>
    /// <param name="filter">The filter to copy.</param>
    /// <param name="qos">The quality of service of the copy.</param>
    /// <returns>The copy.</returns>
    private static MqttTopicFilter Copy(MqttTopicFilter filter, MqttQualityOfServiceLevel qos) =>
        new() { Topic = filter.Topic, QualityOfServiceLevel = qos, NoLocal = filter.NoLocal, RetainAsPublished = filter.RetainAsPublished, RetainHandling = filter.RetainHandling, };
}
