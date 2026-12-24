// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>
/// Reads the topics of the Homie convention. Versions 3 and 4 use homie/device/node/property with attributes in separate topics.
/// Version 5 uses homie/5/device/node/property with one description of the device.
/// </summary>
internal static class HomieReader
{
    /// <summary>The first character of an attribute.</summary>
    private const char Attribute = '$';

    /// <summary>The topic level that contains the name.</summary>
    private const string NameAttribute = "$name";

    /// <summary>The member that contains the name.</summary>
    private const string NameMember = "name";

    /// <summary>Reads a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="store">Receives the device.</param>
    internal static void Read(DeviceMessage message, DeviceStore store)
    {
        var levels = message.Levels.AsSpan(1);
        var version = "Homie 4";
        if (levels.Length > 1 && levels[0] == "5")
        {
            levels = levels[1..];
            version = "Homie 5";
        }

        // Shorter topics and topics of broadcasts such as homie/$broadcast do not belong to a device.
        if (levels.Length <= 1 || levels[0].StartsWith(Attribute))
        {
            return;
        }

        if (store.GetOrAdd($"{version} {levels[0]}", version, levels[0], message) is not { } device)
        {
            return;
        }

        var text = message.Text;
        switch (levels[1..])
        {
            case ["$state"]:
            {
                SetState(device, text);
                break;
            }

            case ["$description"]:
            {
                Describe(message, device, store);
                break;
            }

            case [NameAttribute]:
            {
                device.Name = JsonText.Choose(text, levels[0]);
                break;
            }

            case [var node, var property] when !node.StartsWith(Attribute) && !property.StartsWith(Attribute):
            {
                var known = Find(device, message.Topic, $"{node}/{property}");
                _ = store.Set(device, known with { Value = DeviceMessage.Shorten(text) });
                break;
            }

            case [var node, var property, var attribute] when !node.StartsWith(Attribute) && !property.StartsWith(Attribute):
            {
                var known = Find(device, message.Topic[..^(attribute.Length + 1)], $"{node}/{property}");
                _ = store.Set(device, SetAttribute(known, attribute, text));
                break;
            }
        }
    }

    /// <summary>Reads the description of a device.</summary>
    /// <param name="message">The message.</param>
    /// <param name="device">The device.</param>
    /// <param name="store">Receives the values.</param>
    private static void Describe(DeviceMessage message, Device device, DeviceStore store)
    {
        var json = JsonText.Parse(message.Payload);
        device.Name = JsonText.Choose(JsonText.Get(json, NameMember), device.Name);
        device.Model = JsonText.Get(json, "type");
        var nodes = JsonText.Find(json, "nodes");
        if (nodes.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var topic = message.Topic[..message.Topic.LastIndexOf('/')];
        foreach (var node in nodes.EnumerateObject())
        {
            var properties = JsonText.Find(node.Value, "properties");
            if (properties.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var property in properties.EnumerateObject())
            {
                var id = $"{node.Name}/{property.Name}";
                var name = JsonText.Join(JsonText.Get(node.Value, NameMember), JsonText.Choose(JsonText.Get(property.Value, NameMember), property.Name));
                var unit = JsonText.Get(property.Value, "unit");
                var kind = JsonText.Get(property.Value, "datatype");
                _ = store.Set(device, new(id, name, kind, unit, $"{topic}/{id}", string.Empty));
            }
        }
    }

    /// <summary>Finds a value of a device.</summary>
    /// <param name="device">The device.</param>
    /// <param name="topic">The topic of the value.</param>
    /// <param name="id">The identifier.</param>
    /// <returns>The known value, or a new one.</returns>
    private static DeviceEntity Find(Device device, string topic, string id) =>
        device.Entities.GetValueOrDefault(id) ?? new(id, id, string.Empty, string.Empty, topic, string.Empty);

    /// <summary>Applies an attribute to the description of a value.</summary>
    /// <param name="entity">The value.</param>
    /// <param name="attribute">The attribute.</param>
    /// <param name="text">The content of the attribute.</param>
    /// <returns>The new description.</returns>
    private static DeviceEntity SetAttribute(DeviceEntity entity, string attribute, string text) =>
        attribute switch
        {
            NameAttribute => entity with { Name = JsonText.Choose(text, entity.Id) },
            "$datatype" => entity with { Kind = text },
            "$unit" => entity with { Unit = text },
            _ => entity,
        };

    /// <summary>Reads the state of a device.</summary>
    /// <param name="device">The device.</param>
    /// <param name="text">The state.</param>
    private static void SetState(Device device, string text)
    {
        device.Status = text switch
        {
            "ready" or "alert" => DeviceStatus.Online,
            "disconnected" or "lost" or "sleeping" => DeviceStatus.Offline,
            _ => DeviceStatus.Unknown,
        };
        device.Note = text == "ready" ? string.Empty : $"State: {DeviceMessage.Shorten(JsonText.Choose(text, "removed"))}";
    }
}
