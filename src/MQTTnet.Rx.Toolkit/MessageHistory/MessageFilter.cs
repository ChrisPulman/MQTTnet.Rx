// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Selects messages. A message must meet every condition that is set.</summary>
/// <param name="Topic">Selects the topics.</param>
/// <param name="Text">A part of the payload in any letter case, or an empty text.</param>
/// <param name="Client">A part of the publisher's client identifier in any letter case, or an empty text.</param>
/// <param name="QualityOfService">The quality of service, or null for every level.</param>
/// <param name="Retain">The retain flag, or null for both values.</param>
/// <param name="Origin">The place where the message was observed, or null for every place.</param>
internal sealed record MessageFilter(
    TopicPattern Topic,
    string Text,
    string Client,
    MqttQualityOfServiceLevel? QualityOfService,
    bool? Retain,
    MessageOrigin? Origin)
{
    /// <summary>Gets the filter that selects every message.</summary>
    internal static MessageFilter None { get; } = new(TopicPattern.Any, string.Empty, string.Empty, null, null, null);

    /// <summary>Determines whether a message is selected.</summary>
    /// <param name="message">The message.</param>
    /// <returns><see langword="true"/> when the message meets every condition.</returns>
    internal bool Matches(StoredMessage message) =>
        (Origin is null || message.Origin == Origin)
        && (Retain is null || message.Message.Retain == Retain)
        && (QualityOfService is null || message.Message.QualityOfService == QualityOfService)
        && message.Client.Contains(Client, StringComparison.OrdinalIgnoreCase)
        && Topic.Matches(message.Message.Topic)
        && message.Message.Payload.Contains(Text, StringComparison.OrdinalIgnoreCase);
}
