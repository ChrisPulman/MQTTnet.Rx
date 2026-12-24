// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>
/// Reads the discovery topics of Home Assistant: homeassistant/component/[node/]object/config. The payload describes one entity, or
/// a device with several components.
/// </summary>
internal static class HomeAssistantReader
{
    /// <summary>The number of topic levels without a node.</summary>
    private const int ShortLength = 4;

    /// <summary>The number of topic levels with a node.</summary>
    private const int LongLength = 5;

    /// <summary>Reads a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="store">Receives the device.</param>
    internal static void Read(DeviceMessage message, DeviceStore store)
    {
        if (message.Levels is not { Length: ShortLength or LongLength } levels || levels[^1] != "config")
        {
            return;
        }

        if (message.Payload.Length == 0)
        {
            store.Remove(message.Topic);
            return;
        }

        var json = JsonText.Parse(message.Payload);
        var description = JsonText.Find(json, "device", "dev");
        var objectId = levels[^(1 + 1)];
        var name = JsonText.Choose(JsonText.Get(description, "name"), JsonText.Choose(JsonText.Get(json, "name"), objectId));
        var key = $"Home Assistant {JsonText.Choose(FindIdentifier(description), message.Topic)}";
        if (store.GetOrAdd(key, "Home Assistant", name, message) is not { } device)
        {
            return;
        }

        device.Name = name;
        device.Note = json.ValueKind == JsonValueKind.Undefined ? "The configuration is not a JSON object." : string.Empty;
        device.Model = JsonText.Join(
            JsonText.Get(description, "manufacturer", "mf"),
            JsonText.Get(description, "model", "mdl"),
            JsonText.Get(description, "sw_version", "sw"));
        var entities = new HomeAssistantEntities(device, json, message.Topic);
        if (levels[1] == "device")
        {
            entities.AddComponents();
        }
        else
        {
            entities.AddEntity(levels[1], objectId);
        }

        store.Replace(message.Topic, device, entities.Entities, entities.Links);
    }

    /// <summary>Finds the first identifier or the first connection of a device.</summary>
    /// <param name="description">The device description.</param>
    /// <returns>The identifier, or an empty string.</returns>
    private static string FindIdentifier(JsonElement description)
    {
        var identifiers = JsonText.Find(description, "identifiers", "ids");
        if (identifiers.ValueKind != JsonValueKind.Undefined)
        {
            return JsonText.ToText(GetItem(identifiers, 0));
        }

        // A connection is a pair of its type and its address.
        var connection = GetItem(JsonText.Find(description, "connections", "cns"), 0);
        return JsonText.ToText(GetItem(connection, 1));
    }

    /// <summary>Gets an item of a list.</summary>
    /// <param name="json">The list, or a single value.</param>
    /// <param name="index">The index.</param>
    /// <returns>The item, the single value, or an undefined value when the list is too short.</returns>
    private static JsonElement GetItem(JsonElement json, int index)
    {
        if (json.ValueKind != JsonValueKind.Array)
        {
            return json;
        }

        return index < json.GetArrayLength() ? json[index] : default;
    }
}
