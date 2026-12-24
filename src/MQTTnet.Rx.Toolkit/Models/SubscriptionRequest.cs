// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Stores the options of one requested subscription.</summary>
/// <param name="TopicFilter">The topic filter.</param>
/// <param name="QualityOfService">The requested quality of service.</param>
internal sealed record SubscriptionRequest(string TopicFilter, MqttQualityOfServiceLevel QualityOfService)
{
    /// <summary>Gets a value indicating whether the broker should not return messages published by this client.</summary>
    public bool NoLocal { get; init; }

    /// <summary>Gets a value indicating whether the broker should keep the retain flag set by the publisher.</summary>
    public bool RetainAsPublished { get; init; }

    /// <summary>Gets when the broker sends retained messages for this subscription.</summary>
    public MqttRetainHandling RetainHandling { get; init; }

    /// <summary>Gets the subscription identifier, or zero when none is sent.</summary>
    public uint Identifier { get; init; }

    /// <summary>Gets the user properties sent with the request.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> UserProperties { get; init; } = [];
}
