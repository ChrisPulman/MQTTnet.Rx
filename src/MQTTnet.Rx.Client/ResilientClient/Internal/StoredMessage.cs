// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Text.Json.Serialization;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Describes one message in a queue file.</summary>
internal sealed class StoredMessage
{
    /// <summary>Gets the message identifier.</summary>
    /// <remarks>The value is written even when it is empty, because a queue file must contain it.</remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required Guid Id { get; init; }

    /// <summary>Gets the topic.</summary>
    public required string Topic { get; init; }

    /// <summary>Gets the time when the message was queued.</summary>
    public DateTimeOffset? EnqueuedAt { get; init; }

    /// <summary>Gets the payload.</summary>
    public required byte[] Payload { get; init; }

    /// <summary>Gets the quality of service.</summary>
    public MqttQualityOfServiceLevel QualityOfServiceLevel { get; init; }

    /// <summary>Gets a value indicating whether the server retains the message.</summary>
    public bool Retain { get; init; }

    /// <summary>Gets the payload format.</summary>
    public MqttPayloadFormatIndicator PayloadFormatIndicator { get; init; }

    /// <summary>Gets the content type.</summary>
    public string? ContentType { get; init; }

    /// <summary>Gets the response topic.</summary>
    public string? ResponseTopic { get; init; }

    /// <summary>Gets the correlation data.</summary>
    public byte[]? CorrelationData { get; init; }

    /// <summary>Gets the message expiry interval in seconds.</summary>
    public uint MessageExpiryInterval { get; init; }

    /// <summary>Gets the topic alias.</summary>
    public ushort TopicAlias { get; init; }

    /// <summary>Gets the user properties.</summary>
    public StoredUserProperty[]? UserProperties { get; init; }

    /// <summary>Describes a queued message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The description.</returns>
    internal static StoredMessage FromMessage(ResilientMqttApplicationMessage message)
    {
        var applicationMessage = message.ApplicationMessage!;
        return new()
        {
            Id = message.Id,
            Topic = applicationMessage.Topic,
            EnqueuedAt = message.EnqueuedAt,
            Payload = applicationMessage.Payload.ToArray(),
            QualityOfServiceLevel = applicationMessage.QualityOfServiceLevel,
            Retain = applicationMessage.Retain,
            PayloadFormatIndicator = applicationMessage.PayloadFormatIndicator,
            ContentType = applicationMessage.ContentType,
            ResponseTopic = applicationMessage.ResponseTopic,
            CorrelationData = applicationMessage.CorrelationData,
            MessageExpiryInterval = applicationMessage.MessageExpiryInterval,
            TopicAlias = applicationMessage.TopicAlias,
            UserProperties = applicationMessage.UserProperties?.ConvertAll(StoredUserProperty.FromProperty).ToArray(),
        };
    }

    /// <summary>Restores the queued message.</summary>
    /// <returns>The message.</returns>
    internal ResilientMqttApplicationMessage ToMessage() => new()
    {
        Id = Id,
        EnqueuedAt = EnqueuedAt,
        ApplicationMessage = new()
        {
            Topic = Topic,
            Payload = new(Payload),
            QualityOfServiceLevel = QualityOfServiceLevel,
            Retain = Retain,
            PayloadFormatIndicator = PayloadFormatIndicator,
            ContentType = ContentType,
            ResponseTopic = ResponseTopic,
            CorrelationData = CorrelationData,
            MessageExpiryInterval = MessageExpiryInterval,
            TopicAlias = TopicAlias,
            UserProperties = UserProperties is null ? null : [.. Array.ConvertAll(UserProperties, static property => property.ToProperty())],
        },
    };
}
