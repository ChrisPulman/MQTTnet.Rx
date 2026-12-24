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

/// <summary>Publishes messages of one client with MQTT 5 topic aliases instead of repeated topics.</summary>
/// <param name="client">The MQTT client.</param>
/// <remarks>Every sequence of a client uses the same publisher, because the aliases belong to the connection.</remarks>
internal sealed class TopicAliasPublisher(IMqttClient client)
{
    /// <summary>Holds one publisher for each client, for as long as the client is alive.</summary>
    private static readonly ConditionalWeakTable<IMqttClient, TopicAliasPublisher> Publishers = [];

    /// <summary>Guards the alias table.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the alias of each topic for the current connection.</summary>
    private Dictionary<string, TopicAlias> _aliases = [with(StringComparer.Ordinal)];

    /// <summary>The number of aliases that the broker accepts on the current connection.</summary>
    private ushort _maximum;

    /// <summary>Gets the publisher of a client.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <returns>The publisher, which starts a new alias table for every connection.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static TopicAliasPublisher For(IMqttClient client) => Publishers.GetValue(client, Create);

    /// <summary>Sets the alias limit of a connection that existed before this publisher.</summary>
    /// <param name="maximum">The number of aliases that the broker accepts.</param>
    internal void SetInitialMaximum(ushort maximum)
    {
        lock (_gate)
        {
            _maximum = _maximum == 0 ? maximum : _maximum;
        }
    }

    /// <summary>Publishes a message, with an alias when one is available for its topic.</summary>
    /// <param name="message">The message, which stays unchanged.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The publish result.</returns>
    internal async Task<MqttClientPublishResult> PublishAsync(MqttApplicationMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var alias = message.TopicAlias == 0 ? GetAlias(message.Topic) : null;
        if (alias is null)
        {
            return await client.PublishAsync(message, cancellationToken).ConfigureAwait(false);
        }

        // Only a publish that the broker accepted proves that it knows the alias.
        var topic = alias.IsKnown ? string.Empty : message.Topic;
        var result = await client.PublishAsync(Copy(message, topic, alias.Value), cancellationToken).ConfigureAwait(false);
        alias.IsKnown |= result.IsSuccess;
        return result;
    }

    /// <summary>Creates the publisher of a client.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <returns>The publisher.</returns>
    private static TopicAliasPublisher Create(IMqttClient client)
    {
        var publisher = new TopicAliasPublisher(client);
        client.ConnectingAsync += _ => publisher.ResetAsync(0);
        client.ConnectedAsync += args => publisher.ResetAsync(args.ConnectResult.TopicAliasMaximum);
        return publisher;
    }

    /// <summary>Copies a message with another topic and alias.</summary>
    /// <param name="message">The message to copy.</param>
    /// <param name="topic">The topic of the copy.</param>
    /// <param name="alias">The topic alias of the copy.</param>
    /// <returns>The copy.</returns>
    private static MqttApplicationMessage Copy(MqttApplicationMessage message, string topic, ushort alias) =>
        new()
        {
            Topic = topic,
            TopicAlias = alias,
            ContentType = message.ContentType,
            CorrelationData = message.CorrelationData,
            Dup = message.Dup,
            MessageExpiryInterval = message.MessageExpiryInterval,
            Payload = message.Payload,
            PayloadFormatIndicator = message.PayloadFormatIndicator,
            QualityOfServiceLevel = message.QualityOfServiceLevel,
            ResponseTopic = message.ResponseTopic,
            Retain = message.Retain,
            SubscriptionIdentifiers = message.SubscriptionIdentifiers,
            UserProperties = message.UserProperties,
        };

    /// <summary>Gets the alias of a topic, or assigns a free one.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The alias, or <see langword="null"/> when the broker accepts no more aliases.</returns>
    private TopicAlias? GetAlias(string topic)
    {
        lock (_gate)
        {
            if (_aliases.TryGetValue(topic, out var alias) || _aliases.Count >= _maximum)
            {
                return alias;
            }

            alias = new((ushort)(_aliases.Count + 1));
            _aliases.Add(topic, alias);
            return alias;
        }
    }

    /// <summary>Starts the alias table of a new connection.</summary>
    /// <param name="maximum">The number of aliases that the broker accepts.</param>
    /// <returns>A completed task.</returns>
    private Task ResetAsync(ushort maximum)
    {
        lock (_gate)
        {
            _aliases = [with(StringComparer.Ordinal)];
            _maximum = maximum;
        }

        return Task.CompletedTask;
    }

    /// <summary>Represents an alias of the current connection.</summary>
    /// <param name="value">The alias value.</param>
    private sealed class TopicAlias(ushort value)
    {
        /// <summary>Gets the alias value.</summary>
        internal ushort Value { get; } = value;

        /// <summary>Gets or sets a value indicating whether the broker knows the topic of the alias.</summary>
        internal bool IsKnown { get; set; }
    }
}
