// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Extensions.TopicTemplate;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.TopicTemplate.Reactive;
#else
namespace MQTTnet.Rx.Extensions.TopicTemplate;
#endif

/// <summary>Provides topic-template operations for every client that a sequence emits.</summary>
public static class MqttTopicTemplateSequenceExtensions
{
    /// <summary>Provides topic-template operations for a client sequence.</summary>
    /// <param name="clients">The sequence of connected clients.</param>
    extension(IObservable<IMqttClient> clients)
    {
        /// <summary>Subscribes every emitted client to a topic template.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
        /// <returns>The subscribe results.</returns>
        public IObservable<MqttClientSubscribeResult> SubscribeTopicTemplate(
            MqttTopicTemplate topicTemplate,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            return clients.SelectMany(client => client.SubscribeTopicTemplates(
                [topicTemplate],
                filter => filter.WithQualityOfServiceLevel(qualityOfServiceLevel)));
        }

        /// <summary>Publishes one message with every emitted client.</summary>
        /// <param name="topicTemplate">The parameterized topic template with all parameters supplied.</param>
        /// <param name="configure">Configures the message builder.</param>
        /// <returns>The publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTopicTemplate(
            MqttTopicTemplate topicTemplate,
            Action<MqttApplicationMessageBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            ArgumentNullException.ThrowIfNull(configure);
            return clients.SelectMany(client => client.PublishTopicTemplate(topicTemplate, configure));
        }

        /// <summary>Emits the messages of a topic template that every emitted client receives.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
        /// <returns>The received messages together with their parameters.</returns>
        public IObservable<MqttTopicTemplateMessage> TopicTemplateMessages(
            MqttTopicTemplate topicTemplate,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            return clients.SelectMany(client => client.TopicTemplateMessages(topicTemplate, qualityOfServiceLevel));
        }
    }

    /// <summary>Provides topic-template operations for a client sequence.</summary>
    /// <param name="clients">The asynchronous sequence of connected clients.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Subscribes every emitted client to a topic template.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
        /// <returns>The subscribe results.</returns>
        public IObservableAsync<MqttClientSubscribeResult> SubscribeTopicTemplate(
            MqttTopicTemplate topicTemplate,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            return clients.SelectMany(client => client.ObserveSubscribeTopicTemplates(
                [topicTemplate],
                filter => filter.WithQualityOfServiceLevel(qualityOfServiceLevel)));
        }

        /// <summary>Publishes one message with every emitted client.</summary>
        /// <param name="topicTemplate">The parameterized topic template with all parameters supplied.</param>
        /// <param name="configure">Configures the message builder.</param>
        /// <returns>The publish results.</returns>
        public IObservableAsync<MqttClientPublishResult> PublishTopicTemplate(
            MqttTopicTemplate topicTemplate,
            Action<MqttApplicationMessageBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            ArgumentNullException.ThrowIfNull(configure);
            return clients.SelectMany(client => client.ObservePublishTopicTemplate(topicTemplate, configure));
        }

        /// <summary>Emits the messages of a topic template that every emitted client receives.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
        /// <returns>The received messages together with their parameters.</returns>
        public IObservableAsync<MqttTopicTemplateMessage> TopicTemplateMessages(
            MqttTopicTemplate topicTemplate,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            return clients.SelectMany(client => client.ObserveTopicTemplateMessages(topicTemplate, qualityOfServiceLevel));
        }
    }
}
