// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Async;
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

/// <summary>Provides MQTT 5 topic aliases for received and published messages.</summary>
public static class TopicAliasExtensions
{
    /// <summary>Provides publishing with topic aliases.</summary>
    /// <param name="client">The MQTT client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Publishes messages one after another and replaces repeated topics with topic aliases.</summary>
        /// <param name="messages">The messages. A message that already has an alias is published as it is. Do not use both kinds on one connection, because they share the same numbers.</param>
        /// <param name="topicAliasMaximum">The <see cref="MqttClientConnectResult.TopicAliasMaximum"/> of the current connection, or 0 when the client connects later.</param>
        /// <returns>The publish results in the order of the messages.</returns>
        /// <remarks>Later connections start new aliases with the limit that the broker reports. Topics beyond the
        /// limit are published without an alias. All calls for a client share one alias table.</remarks>
        public IObservable<MqttClientPublishResult> PublishWithTopicAliases(
            IObservable<MqttApplicationMessage> messages,
            ushort topicAliasMaximum)
        {
            var publisher = GetPublisher(client, topicAliasMaximum);
            ArgumentNullException.ThrowIfNull(messages);
            return messages
                .Select(message => Signal.FromAsync(cancellationToken => publisher.PublishAsync(message, cancellationToken)))
                .Concat();
        }

        /// <summary>Publishes messages one after another and replaces repeated topics with topic aliases.</summary>
        /// <param name="messages">The messages. A message that already has an alias is published as it is. Do not use both kinds on one connection, because they share the same numbers.</param>
        /// <param name="topicAliasMaximum">The <see cref="MqttClientConnectResult.TopicAliasMaximum"/> of the current connection, or 0 when the client connects later.</param>
        /// <returns>The publish results in the order of the messages.</returns>
        /// <remarks>Later connections start new aliases with the limit that the broker reports. Topics beyond the
        /// limit are published without an alias. All calls for a client share one alias table.</remarks>
        public IObservableAsync<MqttClientPublishResult> ObservePublishWithTopicAliases(
            IObservableAsync<MqttApplicationMessage> messages,
            ushort topicAliasMaximum)
        {
            var publisher = GetPublisher(client, topicAliasMaximum);
            ArgumentNullException.ThrowIfNull(messages);
            return messages.Select(async (message, cancellationToken) =>
                await publisher.PublishAsync(message, cancellationToken).ConfigureAwait(false));
        }
    }

    /// <summary>Provides alias resolution for received messages.</summary>
    /// <param name="source">The received messages.</param>
    extension(IObservable<MqttApplicationMessageReceivedEventArgs> source)
    {
        /// <summary>Restores the topic of messages that carry only a topic alias.</summary>
        /// <returns>The same messages. A message keeps its empty topic when this sequence did not see the message that defined the alias.</returns>
        /// <remarks><c>SubscribeToTopic</c> and the resilient client resolve aliases themselves.</remarks>
        public IObservable<MqttApplicationMessageReceivedEventArgs> ResolveTopicAliases()
        {
            ArgumentNullException.ThrowIfNull(source);
            return Signal.Defer(() => source.Select(new TopicAliasResolver().Resolve));
        }
    }

    /// <summary>Provides alias resolution for asynchronously received messages.</summary>
    /// <param name="source">The received messages.</param>
    extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source)
    {
        /// <summary>Restores the topic of messages that carry only a topic alias.</summary>
        /// <returns>The same messages. A message keeps its empty topic when this sequence did not see the message that defined the alias.</returns>
        /// <remarks><c>SubscribeToTopic</c> and the resilient client resolve aliases themselves.</remarks>
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> ResolveTopicAliases()
        {
            ArgumentNullException.ThrowIfNull(source);
            return SignalAsync.Defer(() => source.Select(new TopicAliasResolver().Resolve));
        }
    }

    /// <summary>Gets the publisher that owns the aliases of a client.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="topicAliasMaximum">The alias limit of the current connection, or 0.</param>
    /// <returns>The publisher.</returns>
    private static TopicAliasPublisher GetPublisher(IMqttClient client, ushort topicAliasMaximum)
    {
        ArgumentNullException.ThrowIfNull(client);
        var publisher = TopicAliasPublisher.For(client);
        publisher.SetInitialMaximum(topicAliasMaximum);
        return publisher;
    }
}
