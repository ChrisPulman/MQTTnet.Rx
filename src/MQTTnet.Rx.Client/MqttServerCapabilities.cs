// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Formatter;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Describes what a broker announced when it accepted a connection.</summary>
[System.Diagnostics.DebuggerDisplay("MqttServerCapabilities: {MaximumQoS}, {MaximumPacketSize} bytes")]
public sealed record MqttServerCapabilities
{
    /// <summary>The initial size of the buffer that measures packets.</summary>
    private const int BufferSize = 256;

    /// <summary>Gets a value indicating whether the connection uses MQTT 5. Older versions announce no limits.</summary>
    public bool IsMqtt5 { get; init; }

    /// <summary>Gets a value indicating whether the broker resumed an earlier session.</summary>
    public bool IsSessionPresent { get; init; }

    /// <summary>Gets the highest quality of service at which the broker accepts messages.</summary>
    public MqttQualityOfServiceLevel MaximumQoS { get; init; } = MqttQualityOfServiceLevel.ExactlyOnce;

    /// <summary>Gets a value indicating whether the broker stores retained messages.</summary>
    public bool RetainAvailable { get; init; } = true;

    /// <summary>Gets a value indicating whether the broker accepts topic filters with wildcards.</summary>
    public bool WildcardSubscriptionAvailable { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether the broker accepts shared subscriptions. Brokers cannot announce this before
    /// MQTT 5, so the value is <see langword="true"/> for older versions.
    /// </summary>
    public bool SharedSubscriptionAvailable { get; init; } = true;

    /// <summary>Gets a value indicating whether the broker accepts subscription identifiers.</summary>
    public bool SubscriptionIdentifiersAvailable { get; init; }

    /// <summary>Gets the largest packet in bytes that the broker accepts, or <see langword="null"/> without a limit.</summary>
    public uint? MaximumPacketSize { get; init; }

    /// <summary>Gets the number of unacknowledged messages that the broker accepts at the same time.</summary>
    public ushort ReceiveMaximum { get; init; } = ushort.MaxValue;

    /// <summary>Gets the highest topic alias that the broker accepts, or 0 when it accepts none.</summary>
    public ushort TopicAliasMaximum { get; init; }

    /// <summary>Gets the keep-alive period that replaces the client setting, or <see langword="null"/>.</summary>
    public TimeSpan? ServerKeepAlive { get; init; }

    /// <summary>
    /// Gets the announced lifetime of the session in seconds after a disconnect. The value is 0 when an MQTT 5 broker
    /// announces nothing and <see langword="null"/> for older versions.
    /// </summary>
    public uint? SessionExpiryInterval { get; init; }

    /// <summary>Gets the client identifier that the broker assigned, or <see langword="null"/>.</summary>
    public string? AssignedClientIdentifier { get; init; }

    /// <summary>Gets the information from which clients build response topics, or <see langword="null"/>.</summary>
    public string? ResponseInformation { get; init; }

    /// <summary>Gets the other server that the client can use, or <see langword="null"/>.</summary>
    public string? ServerReference { get; init; }

    /// <summary>Reads the capabilities from a connection result.</summary>
    /// <param name="result">The connection result.</param>
    /// <returns>The capabilities, with the defaults of the MQTT specification for values that are not announced.</returns>
    public static MqttServerCapabilities From(MqttClientConnectResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.ReceiveMaximum is not { } receiveMaximum)
        {
            // MQTTnet leaves the MQTT 5 fields empty for older versions, and an empty quality of service means 0.
            return new() { IsSessionPresent = result.IsSessionPresent };
        }

        return new()
        {
            IsMqtt5 = true,
            IsSessionPresent = result.IsSessionPresent,
            MaximumQoS = result.MaximumQoS,
            RetainAvailable = result.RetainAvailable,
            WildcardSubscriptionAvailable = result.WildcardSubscriptionAvailable,
            SharedSubscriptionAvailable = result.SharedSubscriptionAvailable,
            SubscriptionIdentifiersAvailable = result.SubscriptionIdentifiersAvailable,
            MaximumPacketSize = result.MaximumPacketSize is > 0 ? result.MaximumPacketSize : null,
            ReceiveMaximum = receiveMaximum == 0 ? ushort.MaxValue : receiveMaximum,
            TopicAliasMaximum = result.TopicAliasMaximum,
            ServerKeepAlive = result.ServerKeepAlive == 0 ? null : TimeSpan.FromSeconds(result.ServerKeepAlive),
            SessionExpiryInterval = result.SessionExpiryInterval,
            AssignedClientIdentifier = result.AssignedClientIdentifier,
            ResponseInformation = result.ResponseInformation,
            ServerReference = result.ServerReference,
        };
    }

    /// <summary>Finds the reasons for which the broker would refuse a message.</summary>
    /// <param name="message">The message to publish.</param>
    /// <returns>The conflicts, or an empty list when the broker accepts the message.</returns>
    public IReadOnlyList<MqttCapabilityViolation> Validate(MqttApplicationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        List<MqttCapabilityViolation> violations = [];
        if (message.QualityOfServiceLevel > MaximumQoS)
        {
            violations.Add(new(
                MqttServerCapability.MaximumQoS,
                $"The message uses {message.QualityOfServiceLevel} but the broker accepts at most {MaximumQoS}."));
        }

        if (message.Retain && !RetainAvailable)
        {
            violations.Add(new(MqttServerCapability.Retain, "The broker does not store retained messages."));
        }

        if (message.TopicAlias > TopicAliasMaximum)
        {
            violations.Add(new(
                MqttServerCapability.TopicAlias,
                $"The message uses topic alias {message.TopicAlias} but the broker accepts at most {TopicAliasMaximum}."));
        }

        if (MaximumPacketSize is { } maximumPacketSize)
        {
            var packetSize = MeasurePacket(message);
            if (packetSize > maximumPacketSize)
            {
                violations.Add(new(
                    MqttServerCapability.MaximumPacketSize,
                    $"The packet has {packetSize} bytes but the broker accepts at most {maximumPacketSize}."));
            }
        }

        return violations;
    }

    /// <summary>Finds the reasons for which the broker would refuse a subscription.</summary>
    /// <param name="options">The subscription to request.</param>
    /// <returns>The conflicts, or an empty list when the broker accepts the subscription.</returns>
    public IReadOnlyList<MqttCapabilityViolation> Validate(MqttClientSubscribeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        List<MqttCapabilityViolation> violations = [];
        if (options.SubscriptionIdentifier != 0 && !SubscriptionIdentifiersAvailable)
        {
            violations.Add(new(
                MqttServerCapability.SubscriptionIdentifier,
                "The broker does not accept subscription identifiers."));
        }

        foreach (var topicFilter in options.TopicFilters)
        {
            if (!WildcardSubscriptionAvailable && topicFilter.Topic.AsSpan().ContainsAny('+', '#'))
            {
                violations.Add(new(
                    MqttServerCapability.WildcardSubscription,
                    $"The broker does not accept the wildcards of '{topicFilter.Topic}'."));
            }

            if (!SharedSubscriptionAvailable && TopicMatching.GetTopicFilter(topicFilter.Topic) != topicFilter.Topic)
            {
                violations.Add(new(
                    MqttServerCapability.SharedSubscription,
                    $"The broker does not accept the shared subscription '{topicFilter.Topic}'."));
            }
        }

        return violations;
    }

    /// <summary>Measures the PUBLISH packet of a message.</summary>
    /// <param name="message">The message to publish.</param>
    /// <returns>The packet size in bytes, including the fixed header.</returns>
    internal static int MeasurePacket(MqttApplicationMessage message)
    {
        var packet = MqttPublishPacketFactory.Create(message);
        packet.Dup = false;
        if (packet.QualityOfServiceLevel != MqttQualityOfServiceLevel.AtMostOnce)
        {
            // Every identifier has the same size, and the encoder rejects 0.
            packet.PacketIdentifier = 1;
        }

        return new MqttPacketFormatterAdapter(MqttProtocolVersion.V500, new(BufferSize, BufferSize)).Encode(packet).Length;
    }
}
