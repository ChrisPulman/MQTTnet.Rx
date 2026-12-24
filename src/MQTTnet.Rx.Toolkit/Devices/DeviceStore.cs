// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

using System.Runtime.InteropServices;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Stores devices and the topics that belong to them.</summary>
internal sealed class DeviceStore
{
    /// <summary>Limits the number of devices.</summary>
    internal const int MaximumDevices = 2000;

    /// <summary>Limits the number of configuration topics, and of retained messages that wait for a configuration.</summary>
    internal const int MaximumTopics = 20_000;

    /// <summary>Limits the size of a retained message that waits for a configuration.</summary>
    private const int MaximumWaitingSize = 1024;

    /// <summary>Stores the keys of the changed devices.</summary>
    private readonly HashSet<string> _changed = [with(StringComparer.Ordinal)];

    /// <summary>Stores the devices by key.</summary>
    private readonly Dictionary<string, Device> _devices = [with(StringComparer.Ordinal)];

    /// <summary>Stores the uses of each topic.</summary>
    private readonly Dictionary<string, List<TopicLink>> _links = [with(StringComparer.Ordinal)];

    /// <summary>Stores small retained messages, because a broker can send a value before the configuration that explains it.</summary>
    private readonly Dictionary<string, DeviceMessage> _retained = [with(StringComparer.Ordinal)];

    /// <summary>Stores what each configuration topic has added.</summary>
    private readonly Dictionary<string, Source> _sources = [with(StringComparer.Ordinal)];

    /// <summary>Gets the number of devices.</summary>
    internal int Count => _devices.Count;

    /// <summary>Gets the number of devices and values that were not stored because of a limit.</summary>
    internal int DroppedCount { get; private set; }

    /// <summary>Gets a value indicating whether a device has changed since the last call of <see cref="TakeChanges"/>.</summary>
    internal bool HasChanges => _changed.Count != 0;

    /// <summary>Applies a message to every device that uses its topic, and keeps it for later configurations.</summary>
    /// <param name="message">The message.</param>
    internal void Apply(DeviceMessage message)
    {
        if (_links.TryGetValue(message.Topic, out var links))
        {
            links.ForEach(link => Apply(link, message));
        }

        if (!message.IsRetained)
        {
            return;
        }

        _ = _retained.Remove(message.Topic);
        if (message.Payload.Length is > 0 and <= MaximumWaitingSize && _retained.Count < MaximumTopics)
        {
            _retained.Add(message.Topic, message);
        }
    }

    /// <summary>Removes everything.</summary>
    internal void Clear()
    {
        _changed.Clear();
        _devices.Clear();
        _links.Clear();
        _retained.Clear();
        _sources.Clear();
        DroppedCount = 0;
    }

    /// <summary>Finds a device.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The device, or null.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Device? Find(string key) => _devices.GetValueOrDefault(key);

    /// <summary>Finds or adds the device of a message.</summary>
    /// <param name="key">The key.</param>
    /// <param name="protocol">The convention with which the device describes itself.</param>
    /// <param name="name">The name of a new device.</param>
    /// <param name="message">The message.</param>
    /// <returns>The device, or null when the store is full.</returns>
    internal Device? GetOrAdd(string key, string protocol, string name, DeviceMessage message)
    {
        var device = Find(key);
        if (device is null)
        {
            if (_devices.Count >= MaximumDevices)
            {
                DroppedCount++;
                return null;
            }

            device = new(key, protocol) { Name = name };
            _devices.Add(key, device);
        }

        device.LastSeen = message.Time;
        Touch(device);
        return device;
    }

    /// <summary>Removes what a configuration topic has added. A device without other values disappears.</summary>
    /// <param name="topic">The configuration topic.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Remove(string topic) => Remove(topic, null, []);

    /// <summary>Replaces what a configuration topic has added.</summary>
    /// <param name="topic">The configuration topic.</param>
    /// <param name="device">The described device.</param>
    /// <param name="entities">The described values.</param>
    /// <param name="links">The topics of the values and of the device state.</param>
    internal void Replace(string topic, Device device, List<DeviceEntity> entities, List<TopicLink> links)
    {
        Remove(topic, device, entities);
        if (_sources.Count >= MaximumTopics)
        {
            DroppedCount++;
            return;
        }

        _sources.Add(topic, new(device, entities, links));
        entities.ForEach(entity => Set(device, entity));
        foreach (var link in links)
        {
            ref var uses = ref CollectionsMarshal.GetValueRefOrAddDefault(_links, link.Topic, out _);
            (uses ??= []).Add(link);
            if (_retained.TryGetValue(link.Topic, out var message))
            {
                Apply(link, message);
            }
        }
    }

    /// <summary>Adds or replaces a value. A new description without a value keeps the known value.</summary>
    /// <param name="device">The device.</param>
    /// <param name="entity">The value.</param>
    /// <returns><see langword="false"/> when the device has too many values.</returns>
    internal bool Set(Device device, DeviceEntity entity)
    {
        var known = device.Entities.GetValueOrDefault(entity.Id);
        if (known is null && device.Entities.Count >= Device.MaximumEntities)
        {
            DroppedCount++;
            return false;
        }

        device.Entities[entity.Id] = known is not null && entity.Value.Length == 0 ? entity with { Value = known.Value } : entity;
        return true;
    }

    /// <summary>Takes the devices that have changed since the last call.</summary>
    /// <returns>The key and the description of each device. The description is null when the device was removed.</returns>
    internal Dictionary<string, DeviceInfo?> TakeChanges()
    {
        var changes = new Dictionary<string, DeviceInfo?>(_changed.Count, StringComparer.Ordinal);
        foreach (var key in _changed)
        {
            changes.Add(key, Find(key)?.ToInfo());
        }

        _changed.Clear();
        return changes;
    }

    /// <summary>Marks a device as changed.</summary>
    /// <param name="device">The device.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Touch(Device device) => _changed.Add(device.Key);

    /// <summary>Applies a message to one device.</summary>
    /// <param name="link">The use of the topic.</param>
    /// <param name="message">The message.</param>
    private void Apply(TopicLink link, DeviceMessage message)
    {
        link.Apply(message);
        Touch(link.Device);
    }

    /// <summary>Removes what a configuration topic has added and no longer describes.</summary>
    /// <param name="topic">The configuration topic.</param>
    /// <param name="device">The device that the topic describes now, or null.</param>
    /// <param name="entities">The values that the topic describes now.</param>
    private void Remove(string topic, Device? device, List<DeviceEntity> entities)
    {
        if (!_sources.Remove(topic, out var earlier))
        {
            return;
        }

        foreach (var link in earlier.Links)
        {
            var uses = _links[link.Topic];
            _ = uses.Remove(link);
            if (uses.Count == 0)
            {
                _ = _links.Remove(link.Topic);
            }
        }

        HashSet<string> kept = [with(StringComparer.Ordinal)];
        if (device == earlier.Device)
        {
            entities.ForEach(entity => kept.Add(entity.Id));
        }

        foreach (var entity in earlier.Entities)
        {
            if (!kept.Contains(entity.Id))
            {
                _ = earlier.Device.Entities.Remove(entity.Id);
            }
        }

        Touch(earlier.Device);
        if (device != earlier.Device && earlier.Device.Entities.Count == 0)
        {
            _ = _devices.Remove(earlier.Device.Key);
        }
    }

    /// <summary>Stores what a configuration topic has added.</summary>
    /// <param name="Device">The device.</param>
    /// <param name="Entities">The values.</param>
    /// <param name="Links">The topics.</param>
    private sealed record Source(Device Device, List<DeviceEntity> Entities, List<TopicLink> Links);
}
