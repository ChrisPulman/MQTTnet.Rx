// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Connects a topic with a value or the state of a device.</summary>
/// <param name="Topic">The topic.</param>
/// <param name="Device">The device.</param>
/// <param name="EntityId">The identifier of the value, or null when the topic carries the state of the device.</param>
/// <param name="Online">The payload of a reachable device.</param>
/// <param name="Offline">The payload of an unreachable device.</param>
internal sealed record TopicLink(string Topic, Device Device, string? EntityId, string Online, string Offline)
{
    /// <summary>Applies a message to the device.</summary>
    /// <param name="message">The message.</param>
    internal void Apply(DeviceMessage message)
    {
        Device.LastSeen = message.Time;
        if (EntityId is null)
        {
            Device.Status = GetStatus(message.Text);
            return;
        }

        if (Device.Entities.TryGetValue(EntityId, out var entity))
        {
            Device.Entities[EntityId] = entity with { Value = DeviceMessage.Shorten(message.Text) };
        }
    }

    /// <summary>Reads a state.</summary>
    /// <param name="payload">The payload.</param>
    /// <returns>The state, which stays unchanged when the payload is unknown.</returns>
    private DeviceStatus GetStatus(string payload)
    {
        if (payload == Online)
        {
            return DeviceStatus.Online;
        }

        return payload == Offline ? DeviceStatus.Offline : Device.Status;
    }
}
