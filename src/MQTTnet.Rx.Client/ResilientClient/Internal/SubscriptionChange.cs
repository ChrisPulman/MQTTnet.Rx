// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Describes one requested subscription or unsubscription.</summary>
/// <param name="Topic">The topic filter text.</param>
/// <param name="Filter">The topic filter to subscribe, or <see langword="null"/> to unsubscribe.</param>
/// <param name="SubscriptionIdentifier">The MQTT 5 subscription identifier, or 0 for none.</param>
/// <param name="UserProperties">The MQTT 5 user properties of the packet.</param>
internal sealed record SubscriptionChange(
    string Topic,
    MqttTopicFilter? Filter,
    uint SubscriptionIdentifier,
    List<MqttUserProperty>? UserProperties)
{
    /// <summary>Determines whether two changes can share one packet.</summary>
    /// <param name="other">The other change.</param>
    /// <returns><see langword="true"/> when the packet properties are equal.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool HasSamePacketProperties(SubscriptionChange other) =>
        SubscriptionIdentifier == other.SubscriptionIdentifier && ReferenceEquals(UserProperties, other.UserProperties);
}
