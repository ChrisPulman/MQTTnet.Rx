// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Reads and removes the messages that a broker retains.</summary>
/// <remarks>
/// Reading subscribes to the topic filter and unsubscribes at the end. This also ends another subscription of the same
/// client to the same filter, so use a filter that the client does not use elsewhere.
/// </remarks>
public static class RetainedMessageExtensions
{
    /// <summary>Provides retained message operations for MQTT clients.</summary>
    /// <param name="client">The MQTT client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Removes the retained message of a topic.</summary>
        /// <param name="topic">The topic.</param>
        /// <returns>The answer of the broker.</returns>
        /// <exception cref="MqttProtocolViolationException">The topic is empty or has wildcards.</exception>
        public IObservable<MqttClientPublishResult> ClearRetainedMessage(string topic)
        {
            ArgumentNullException.ThrowIfNull(client);
            MqttTopicValidator.ThrowIfInvalid(topic);
            return Signal.FromAsync(cancellationToken => client.PublishAsync(CreateClearMessage(topic), cancellationToken));
        }

        /// <summary>Removes the retained message of a topic asynchronously.</summary>
        /// <param name="topic">The topic.</param>
        /// <returns>The answer of the broker.</returns>
        /// <exception cref="MqttProtocolViolationException">The topic is empty or has wildcards.</exception>
        public IObservableAsync<MqttClientPublishResult> ObserveClearRetainedMessage(string topic)
        {
            ArgumentNullException.ThrowIfNull(client);
            MqttTopicValidator.ThrowIfInvalid(topic);
            return CreateObservable.FromAsyncTask(
                cancellationToken => client.PublishAsync(CreateClearMessage(topic), cancellationToken));
        }

        /// <summary>Collects the retained messages of a topic filter.</summary>
        /// <param name="topicFilter">The topic filter.</param>
        /// <param name="quietPeriod">The time without a further message after which the collection is complete.</param>
        /// <returns>One list with all retained messages.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IReadOnlyList<MqttApplicationMessage>> GetRetainedMessages(
            string topicFilter,
            in TimeSpan quietPeriod) =>
            client.GetRetainedMessages(topicFilter, quietPeriod, TimeProvider.System);

        /// <summary>Collects the retained messages of a topic filter.</summary>
        /// <param name="topicFilter">The topic filter.</param>
        /// <param name="quietPeriod">The time without a further message after which the collection is complete.</param>
        /// <param name="timeProvider">The clock that measures the quiet period.</param>
        /// <returns>One list with all retained messages.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The quiet period is not positive.</exception>
        public IObservable<IReadOnlyList<MqttApplicationMessage>> GetRetainedMessages(
            string topicFilter,
            in TimeSpan quietPeriod,
            TimeProvider timeProvider)
        {
            ThrowIfReadInvalid(client, topicFilter, quietPeriod, timeProvider);
            var period = quietPeriod;
            return Signal.FromAsync(cancellationToken =>
                MqttRetainedMessageReader.ReadAsync(client, topicFilter, period, timeProvider, cancellationToken));
        }

        /// <summary>Collects the retained messages of a topic filter asynchronously.</summary>
        /// <param name="topicFilter">The topic filter.</param>
        /// <param name="quietPeriod">The time without a further message after which the collection is complete.</param>
        /// <returns>One list with all retained messages.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IReadOnlyList<MqttApplicationMessage>> ObserveGetRetainedMessages(
            string topicFilter,
            in TimeSpan quietPeriod) =>
            client.ObserveGetRetainedMessages(topicFilter, quietPeriod, TimeProvider.System);

        /// <summary>Collects the retained messages of a topic filter asynchronously.</summary>
        /// <param name="topicFilter">The topic filter.</param>
        /// <param name="quietPeriod">The time without a further message after which the collection is complete.</param>
        /// <param name="timeProvider">The clock that measures the quiet period.</param>
        /// <returns>One list with all retained messages.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The quiet period is not positive.</exception>
        public IObservableAsync<IReadOnlyList<MqttApplicationMessage>> ObserveGetRetainedMessages(
            string topicFilter,
            in TimeSpan quietPeriod,
            TimeProvider timeProvider)
        {
            ThrowIfReadInvalid(client, topicFilter, quietPeriod, timeProvider);
            var period = quietPeriod;
            return CreateObservable.FromAsyncTask(cancellationToken =>
                MqttRetainedMessageReader.ReadAsync(client, topicFilter, period, timeProvider, cancellationToken));
        }
    }

    /// <summary>Provides retained message operations for synchronous MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservable<IMqttClient> clients)
    {
        /// <summary>Removes the retained message of a topic each time a client is emitted.</summary>
        /// <param name="topic">The topic.</param>
        /// <returns>The answers of the broker.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> ClearRetainedMessage(string topic) =>
            clients.SelectMany(client => client.ClearRetainedMessage(topic));

        /// <summary>Collects the retained messages of a topic filter each time a client is emitted.</summary>
        /// <param name="topicFilter">The topic filter.</param>
        /// <param name="quietPeriod">The time without a further message after which the collection is complete.</param>
        /// <returns>One list with all retained messages for each emitted client.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IReadOnlyList<MqttApplicationMessage>> GetRetainedMessages(
            string topicFilter,
            TimeSpan quietPeriod) =>
            clients.SelectMany(client => client.GetRetainedMessages(topicFilter, quietPeriod));
    }

    /// <summary>Provides retained message operations for asynchronous MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Removes the retained message of a topic each time a client is emitted.</summary>
        /// <param name="topic">The topic.</param>
        /// <returns>The answers of the broker.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> ClearRetainedMessage(string topic) =>
            clients.SelectMany(client => client.ObserveClearRetainedMessage(topic));

        /// <summary>Collects the retained messages of a topic filter each time a client is emitted.</summary>
        /// <param name="topicFilter">The topic filter.</param>
        /// <param name="quietPeriod">The time without a further message after which the collection is complete.</param>
        /// <returns>One list with all retained messages for each emitted client.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IReadOnlyList<MqttApplicationMessage>> GetRetainedMessages(
            string topicFilter,
            TimeSpan quietPeriod) =>
            clients.SelectMany(client => client.ObserveGetRetainedMessages(topicFilter, quietPeriod));
    }

    /// <summary>Creates the message that removes a retained message.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>A retained message without a payload.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage CreateClearMessage(string topic) =>
        new() { Topic = topic, Retain = true, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce };

    /// <summary>Validates the arguments of a read operation.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="topicFilter">The topic filter.</param>
    /// <param name="quietPeriod">The quiet period.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <exception cref="ArgumentOutOfRangeException">The quiet period is not positive.</exception>
    private static void ThrowIfReadInvalid(
        IMqttClient client,
        string topicFilter,
        in TimeSpan quietPeriod,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(client);
        MqttTopicValidator.ThrowIfInvalidSubscribe(topicFilter);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(quietPeriod, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(timeProvider);
    }
}
