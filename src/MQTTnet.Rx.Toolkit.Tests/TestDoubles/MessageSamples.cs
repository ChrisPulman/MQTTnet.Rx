// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Creates messages for tests that need no broker.</summary>
internal static class MessageSamples
{
    /// <summary>The value of the secret user property.</summary>
    internal const string Secret = "abc123";

    /// <summary>The response topic of a complete message.</summary>
    internal const string ResponseTopic = "plant/reply";

    /// <summary>The content type of a complete message.</summary>
    internal const string TextType = "text/plain";

    /// <summary>The expiry time of a complete message in seconds.</summary>
    internal const uint Expiry = 90;

    /// <summary>The time of the created messages.</summary>
    internal static readonly DateTimeOffset Time = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Creates a received message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload text.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ReceivedMqttMessage Create(string topic, string payload) => Create(topic, Encoding.UTF8.GetBytes(payload), static _ => { });

    /// <summary>Creates a received message with other properties.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="prepare">Sets the other properties.</param>
    /// <returns>The message.</returns>
    internal static ReceivedMqttMessage Create(string topic, byte[] payload, Action<MqttApplicationMessage> prepare)
    {
        var message = new MqttApplicationMessage { Topic = topic, Payload = new(payload) };
        prepare(message);
        return message.ToReceivedMqttMessage("Test", TimeProvider.System) with { Timestamp = Time };
    }

    /// <summary>Creates a retained message with every MQTT 5 property and a secret user property.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ReceivedMqttMessage CreateComplete(string topic, byte[] payload) => Create(topic, payload, static message =>
    {
        message.QualityOfServiceLevel = MqttQualityOfServiceLevel.ExactlyOnce;
        message.Retain = true;
        message.Dup = true;
        message.TopicAlias = 1;
        message.SubscriptionIdentifiers = [1];
        message.PayloadFormatIndicator = MqttPayloadFormatIndicator.CharacterData;
        message.ContentType = TextType;
        message.ResponseTopic = ResponseTopic;
        message.CorrelationData = [0xAB, 0xCD];
        message.MessageExpiryInterval = Expiry;
        message.UserProperties = [new("site", "north"u8.ToArray()), new("X-Access-Token", "abc123"u8.ToArray())];
    });

    /// <summary>Creates a message observed by the client.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload text.</param>
    /// <returns>The observed message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ObservedMessage Observe(string topic, string payload) => FromClient(Create(topic, payload));

    /// <summary>Lets the client observe a message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The observed message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ObservedMessage FromClient(ReceivedMqttMessage message) => new(message, MessageOrigin.Client, null, null);

    /// <summary>Lets the embedded broker observe a message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The observed message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ObservedMessage FromBroker(ReceivedMqttMessage message) => new(message, MessageOrigin.Broker, "press-7", "operator");

    /// <summary>Stores a message observed by the client.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload text.</param>
    /// <returns>The stored message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static StoredMessage Store(string topic, string payload) => new(1, Observe(topic, payload));
}
