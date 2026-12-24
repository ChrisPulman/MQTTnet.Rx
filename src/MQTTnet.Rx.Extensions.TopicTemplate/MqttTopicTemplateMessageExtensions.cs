// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Extensions.TopicTemplate;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.TopicTemplate.Reactive;
#else
namespace MQTTnet.Rx.Extensions.TopicTemplate;
#endif

/// <summary>Provides topic-template streams that keep each message together with its parameters.</summary>
public static class MqttTopicTemplateMessageExtensions
{
    /// <summary>Provides template messages for an MQTT client.</summary>
    /// <param name="client">The connected client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Subscribes to a template and emits the received messages together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <returns>A cold sequence that fails when the broker refuses the subscription.</returns>
        /// <remarks>
        /// Every subscription owns one broker subscription and removes it when it is disposed. A second subscription to the
        /// same filter on this client therefore stops receiving as well. A client that reconnects with a clean session must
        /// be subscribed again.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttTopicTemplateMessage> TopicTemplateMessages(MqttTopicTemplate topicTemplate) =>
            client.TopicTemplateMessages(topicTemplate, MqttQualityOfServiceLevel.AtMostOnce, false);

        /// <summary>Subscribes to a template and emits the received messages together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
        /// <returns>A cold sequence that fails when the broker refuses the subscription.</returns>
        /// <remarks>
        /// Every subscription owns one broker subscription and removes it when it is disposed. A second subscription to the
        /// same filter on this client therefore stops receiving as well. A client that reconnects with a clean session must
        /// be subscribed again.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttTopicTemplateMessage> TopicTemplateMessages(
            MqttTopicTemplate topicTemplate,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            client.TopicTemplateMessages(topicTemplate, qualityOfServiceLevel, false);

        /// <summary>Subscribes to a template and emits the received messages together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
        /// <param name="subtree">Whether to include the topic subtree.</param>
        /// <returns>A cold sequence that fails when the broker refuses the subscription.</returns>
        /// <remarks>
        /// Every subscription owns one broker subscription and removes it when it is disposed. A second subscription to the
        /// same filter on this client therefore stops receiving as well. A client that reconnects with a clean session must
        /// be subscribed again.
        /// </remarks>
        public IObservable<MqttTopicTemplateMessage> TopicTemplateMessages(
            MqttTopicTemplate topicTemplate,
            MqttQualityOfServiceLevel qualityOfServiceLevel,
            bool subtree)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            return Signal.Create<MqttTopicTemplateMessage>(async (observer, cancellationToken) =>
                await TopicTemplateOperation.SubscribeAsync(
                        client,
                        topicTemplate,
                        qualityOfServiceLevel,
                        subtree,
                        message =>
                        {
                            observer.OnNext(message);
                            return ValueTask.CompletedTask;
                        },
                        cancellationToken)
                    .ConfigureAwait(false));
        }

        /// <summary>Subscribes to a template and emits the received messages together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <returns>A cold asynchronous sequence that fails when the broker refuses the subscription.</returns>
        /// <remarks>
        /// Every subscription owns one broker subscription and removes it when it is disposed. A second subscription to the
        /// same filter on this client therefore stops receiving as well. A client that reconnects with a clean session must
        /// be subscribed again.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttTopicTemplateMessage> ObserveTopicTemplateMessages(MqttTopicTemplate topicTemplate) =>
            client.ObserveTopicTemplateMessages(topicTemplate, MqttQualityOfServiceLevel.AtMostOnce, false);

        /// <summary>Subscribes to a template and emits the received messages together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
        /// <returns>A cold asynchronous sequence that fails when the broker refuses the subscription.</returns>
        /// <remarks>
        /// Every subscription owns one broker subscription and removes it when it is disposed. A second subscription to the
        /// same filter on this client therefore stops receiving as well. A client that reconnects with a clean session must
        /// be subscribed again.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttTopicTemplateMessage> ObserveTopicTemplateMessages(
            MqttTopicTemplate topicTemplate,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            client.ObserveTopicTemplateMessages(topicTemplate, qualityOfServiceLevel, false);

        /// <summary>Subscribes to a template and emits the received messages together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
        /// <param name="subtree">Whether to include the topic subtree.</param>
        /// <returns>A cold asynchronous sequence that fails when the broker refuses the subscription.</returns>
        /// <remarks>
        /// Every subscription owns one broker subscription and removes it when it is disposed. A second subscription to the
        /// same filter on this client therefore stops receiving as well. A client that reconnects with a clean session must
        /// be subscribed again.
        /// </remarks>
        public IObservableAsync<MqttTopicTemplateMessage> ObserveTopicTemplateMessages(
            MqttTopicTemplate topicTemplate,
            MqttQualityOfServiceLevel qualityOfServiceLevel,
            bool subtree)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            return SignalAsync.Create<MqttTopicTemplateMessage>(async (observer, cancellationToken) =>
            {
                var subscription = await TopicTemplateOperation.SubscribeAsync(
                        client,
                        topicTemplate,
                        qualityOfServiceLevel,
                        subtree,
                        message => observer.OnNextAsync(message, cancellationToken),
                        cancellationToken)
                    .ConfigureAwait(false);
                return new MultipleDisposableAsync(subscription);
            });
        }
    }

    /// <summary>Provides template messages for a received message stream.</summary>
    /// <param name="source">The received message stream.</param>
    extension(IObservable<MqttApplicationMessageReceivedEventArgs> source)
    {
        /// <summary>Selects the messages that match a template together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <returns>The matching messages.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttTopicTemplateMessage> SelectTopicTemplateMessages(MqttTopicTemplate topicTemplate) =>
            source.SelectTopicTemplateMessages(topicTemplate, false);

        /// <summary>Selects the messages that match a template together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="subtree">Whether to include the topic subtree.</param>
        /// <returns>The matching messages.</returns>
        public IObservable<MqttTopicTemplateMessage> SelectTopicTemplateMessages(
            MqttTopicTemplate topicTemplate,
            bool subtree)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            var parser = TopicTemplateOperation.GetParser(topicTemplate, subtree);
            return source
                .WhereTopicTemplate(parser)
                .Select(value => new MqttTopicTemplateMessage(
                    value.ApplicationMessage,
                    TopicTemplateOperation.ReadParameters(parser, value.ApplicationMessage.Topic)));
        }

        /// <summary>Extracts topic template parameters from received messages.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="subtree">Whether to include the topic subtree.</param>
        /// <returns>The template parameter stream.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IReadOnlyDictionary<string, string>> SelectTopicTemplateParameters(
            MqttTopicTemplate topicTemplate,
            bool subtree) =>
            source.SelectTopicTemplateMessages(topicTemplate, subtree).Select(static value => value.Parameters);
    }

    /// <summary>Provides template messages for a received message stream.</summary>
    /// <param name="source">The asynchronous received message stream.</param>
    extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source)
    {
        /// <summary>Selects the messages that match a template together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <returns>The matching messages.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttTopicTemplateMessage> SelectTopicTemplateMessages(MqttTopicTemplate topicTemplate) =>
            source.SelectTopicTemplateMessages(topicTemplate, false);

        /// <summary>Selects the messages that match a template together with their parameters.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="subtree">Whether to include the topic subtree.</param>
        /// <returns>The matching messages.</returns>
        public IObservableAsync<MqttTopicTemplateMessage> SelectTopicTemplateMessages(
            MqttTopicTemplate topicTemplate,
            bool subtree)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(topicTemplate);
            var parser = TopicTemplateOperation.GetParser(topicTemplate, subtree);
            return source
                .WhereTopicTemplate(parser)
                .Select(value => new MqttTopicTemplateMessage(
                    value.ApplicationMessage,
                    TopicTemplateOperation.ReadParameters(parser, value.ApplicationMessage.Topic)));
        }

        /// <summary>Extracts topic template parameters from received messages.</summary>
        /// <param name="topicTemplate">The topic template.</param>
        /// <param name="subtree">Whether to include the topic subtree.</param>
        /// <returns>The template parameter stream.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IReadOnlyDictionary<string, string>> SelectTopicTemplateParameters(
            MqttTopicTemplate topicTemplate,
            bool subtree) =>
            source.SelectTopicTemplateMessages(topicTemplate, subtree).Select(static value => value.Parameters);
    }
}
