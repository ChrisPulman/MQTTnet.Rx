// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Extensions.TopicTemplate;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.TopicTemplate.Reactive;
#else
namespace MQTTnet.Rx.Extensions.TopicTemplate;
#endif

/// <summary>Provides topic-template operations that change several subscriptions or remove one.</summary>
public static class MqttTopicTemplateSubscriptionExtensions
{
    /// <summary>Provides subscription operations for an MQTT client.</summary>
    /// <param name="client">The connected client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Unsubscribes from a topic template.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <returns>A cold unsubscribe operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientUnsubscribeResult> UnsubscribeTopicTemplate(MqttTopicTemplate topicTemplate) =>
            client.UnsubscribeTopicTemplate(topicTemplate, false);

        /// <summary>Unsubscribes from a topic template.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="subscribeTreeRoot">Whether the subscription includes the whole topic tree.</param>
        /// <returns>A cold unsubscribe operation.</returns>
        public IObservable<MqttClientUnsubscribeResult> UnsubscribeTopicTemplate(
            MqttTopicTemplate topicTemplate,
            bool subscribeTreeRoot)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            var options = new MqttClientUnsubscribeOptionsBuilder()
                .WithTopicFilter(TopicTemplateOperation.GetTopicFilter(topicTemplate, subscribeTreeRoot))
                .Build();
            return Signal.FromAsync(cancellationToken => client.UnsubscribeAsync(options, cancellationToken));
        }

        /// <summary>Subscribes to several topic templates with one request.</summary>
        /// <param name="topicTemplates">The topic templates.</param>
        /// <returns>A cold subscribe operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientSubscribeResult> SubscribeTopicTemplates(
            IEnumerable<MqttTopicTemplate> topicTemplates) =>
            client.SubscribeTopicTemplates(topicTemplates, static _ => { });

        /// <summary>Subscribes to several topic templates with one request.</summary>
        /// <param name="topicTemplates">The topic templates.</param>
        /// <param name="configure">Configures the topic filter of every template.</param>
        /// <returns>A cold subscribe operation.</returns>
        public IObservable<MqttClientSubscribeResult> SubscribeTopicTemplates(
            IEnumerable<MqttTopicTemplate> topicTemplates,
            Action<MqttTopicFilterBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(client);
            var options = BuildSubscribeOptions(topicTemplates, configure);
            return Signal.FromAsync(cancellationToken => client.SubscribeAsync(options, cancellationToken));
        }

        /// <summary>Unsubscribes from a topic template.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <returns>A cold asynchronous unsubscribe operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientUnsubscribeResult> ObserveUnsubscribeTopicTemplate(MqttTopicTemplate topicTemplate) =>
            client.ObserveUnsubscribeTopicTemplate(topicTemplate, false);

        /// <summary>Unsubscribes from a topic template.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="subscribeTreeRoot">Whether the subscription includes the whole topic tree.</param>
        /// <returns>A cold asynchronous unsubscribe operation.</returns>
        public IObservableAsync<MqttClientUnsubscribeResult> ObserveUnsubscribeTopicTemplate(
            MqttTopicTemplate topicTemplate,
            bool subscribeTreeRoot)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            var options = new MqttClientUnsubscribeOptionsBuilder()
                .WithTopicFilter(TopicTemplateOperation.GetTopicFilter(topicTemplate, subscribeTreeRoot))
                .Build();
            return TopicTemplateOperation.Observe(cancellationToken => client.UnsubscribeAsync(options, cancellationToken));
        }

        /// <summary>Subscribes to several topic templates with one request.</summary>
        /// <param name="topicTemplates">The topic templates.</param>
        /// <returns>A cold asynchronous subscribe operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientSubscribeResult> ObserveSubscribeTopicTemplates(
            IEnumerable<MqttTopicTemplate> topicTemplates) =>
            client.ObserveSubscribeTopicTemplates(topicTemplates, static _ => { });

        /// <summary>Subscribes to several topic templates with one request.</summary>
        /// <param name="topicTemplates">The topic templates.</param>
        /// <param name="configure">Configures the topic filter of every template.</param>
        /// <returns>A cold asynchronous subscribe operation.</returns>
        public IObservableAsync<MqttClientSubscribeResult> ObserveSubscribeTopicTemplates(
            IEnumerable<MqttTopicTemplate> topicTemplates,
            Action<MqttTopicFilterBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(client);
            var options = BuildSubscribeOptions(topicTemplates, configure);
            return TopicTemplateOperation.Observe(cancellationToken => client.SubscribeAsync(options, cancellationToken));
        }
    }

    /// <summary>Builds one subscribe request for several templates.</summary>
    /// <param name="topicTemplates">The topic templates.</param>
    /// <param name="configure">Configures the topic filter of every template.</param>
    /// <returns>The subscribe options.</returns>
    /// <exception cref="ArgumentException"><paramref name="topicTemplates"/> is empty.</exception>
    private static MqttClientSubscribeOptions BuildSubscribeOptions(
        IEnumerable<MqttTopicTemplate> topicTemplates,
        Action<MqttTopicFilterBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(topicTemplates);
        ArgumentNullException.ThrowIfNull(configure);
        var options = new MqttClientSubscribeOptions();
        foreach (var topicTemplate in topicTemplates)
        {
            var filter = topicTemplate.BuildFilter();
            configure(filter);
            options.TopicFilters.Add(filter.Build());
        }

        return options.TopicFilters.Count > 0
            ? options
            : throw new ArgumentException("At least one topic template is required.", nameof(topicTemplates));
    }
}
