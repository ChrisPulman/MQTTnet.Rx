// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Rx.Toolkit.Devices;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Sends messages to a device registry and keeps the described devices.</summary>
internal sealed class DeviceFeed
{
    /// <summary>Gets the devices by key.</summary>
    internal Dictionary<string, DeviceInfo> Devices { get; } = [with(StringComparer.Ordinal)];

    /// <summary>Gets the changes of the last message.</summary>
    internal DeviceChanges? LastChanges { get; private set; }

    /// <summary>Gets the registry.</summary>
    internal DeviceRegistry Registry { get; } = new();

    /// <summary>Finds a value of a device.</summary>
    /// <param name="device">The key of the device.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns>The value, or null.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal DeviceEntity? Find(string device, string name) => Registry.GetEntities(device).Find(entity => entity.Name == name);

    /// <summary>Sends a retained text message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Send(string topic, string payload) => Send(topic, Encoding.UTF8.GetBytes(payload), true);

    /// <summary>Sends a message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="isRetained">Whether the message is retained.</param>
    internal void Send(string topic, byte[] payload, bool isRetained)
    {
        _ = Registry.Read(new(topic, payload, isRetained, DateTimeOffset.UnixEpoch));
        LastChanges = Registry.TakeChanges();
        foreach (var (key, device) in LastChanges.Devices)
        {
            if (device is null)
            {
                _ = Devices.Remove(key);
            }
            else
            {
                Devices[key] = device;
            }
        }
    }
}
