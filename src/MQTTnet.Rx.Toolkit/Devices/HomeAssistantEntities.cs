// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Collects the values and topics of one Home Assistant configuration.</summary>
/// <param name="device">The device.</param>
/// <param name="root">The configuration.</param>
/// <param name="topic">The configuration topic.</param>
internal sealed class HomeAssistantEntities(Device device, JsonElement root, string topic)
{
    /// <summary>Stores the base topic that the configuration abbreviates.</summary>
    private readonly string _prefix = JsonText.Get(root, "~");

    /// <summary>Gets the values.</summary>
    internal List<DeviceEntity> Entities { get; } = [];

    /// <summary>Gets the topics.</summary>
    internal List<TopicLink> Links { get; } = [];

    /// <summary>Adds every component of a device configuration.</summary>
    internal void AddComponents()
    {
        var components = JsonText.Find(root, "components", "cmps");
        if (components.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var component in components.EnumerateObject())
        {
            Add($"{topic}#{component.Name}", JsonText.Get(component.Value, "platform", "p"), component.Value, component.Name);
            AddAvailability(root);
        }
    }

    /// <summary>Adds the entity of an entity configuration.</summary>
    /// <param name="component">The kind of the entity.</param>
    /// <param name="fallbackName">The name of an entity without a name.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void AddEntity(string component, string fallbackName) => Add(topic, component, root, fallbackName);

    /// <summary>Adds one entity.</summary>
    /// <param name="id">The identifier.</param>
    /// <param name="component">The kind of the entity.</param>
    /// <param name="json">The description of the entity.</param>
    /// <param name="fallbackName">The name of an entity without a name.</param>
    private void Add(string id, string component, JsonElement json, string fallbackName)
    {
        var state = GetTopic(json, "state_topic", "stat_t");
        Entities.Add(new(
            id,
            JsonText.Choose(JsonText.Get(json, "name"), fallbackName),
            component,
            JsonText.Get(json, "unit_of_measurement", "unit_of_meas"),
            JsonText.Choose(state, GetTopic(json, "command_topic", "cmd_t")),
            string.Empty));
        if (state.Length != 0)
        {
            Links.Add(new(state, device, id, string.Empty, string.Empty));
        }

        AddAvailability(json);
    }

    /// <summary>Adds the topics that report whether the device is reachable.</summary>
    /// <param name="json">The description of the entity or of the device.</param>
    private void AddAvailability(JsonElement json)
    {
        AddAvailabilityTopic(json, JsonText.Get(json, "availability_topic", "avty_t"));
        var list = JsonText.Find(json, "availability", "avty");
        if (list.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var item in list.EnumerateArray())
        {
            AddAvailabilityTopic(item, JsonText.Get(item, nameof(topic), "t"));
        }
    }

    /// <summary>Adds a topic that reports whether the device is reachable.</summary>
    /// <param name="json">The description, which can contain the payloads.</param>
    /// <param name="value">The topic, or an empty string.</param>
    private void AddAvailabilityTopic(JsonElement json, string value)
    {
        if (value.Length == 0)
        {
            return;
        }

        var link = new TopicLink(
            Expand(value),
            device,
            null,
            JsonText.Choose(JsonText.Get(json, "payload_available", "pl_avail"), "online"),
            JsonText.Choose(JsonText.Get(json, "payload_not_available", "pl_not_avail"), "offline"));
        if (!Links.Contains(link))
        {
            Links.Add(link);
        }
    }

    /// <summary>Replaces the abbreviation of the base topic at the start or the end of a topic.</summary>
    /// <param name="value">The topic.</param>
    /// <returns>The complete topic.</returns>
    private string Expand(string value)
    {
        var text = value.StartsWith('~') ? _prefix + value[1..] : value;
        return text.EndsWith('~') ? text[..^1] + _prefix : text;
    }

    /// <summary>Reads a topic of an entity. Components can share a topic of the device configuration.</summary>
    /// <param name="json">The description of the entity.</param>
    /// <param name="name">The name.</param>
    /// <param name="abbreviation">The short name.</param>
    /// <returns>The topic, or an empty string.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private string GetTopic(JsonElement json, string name, string abbreviation) =>
        Expand(JsonText.Choose(JsonText.Get(json, name, abbreviation), JsonText.Get(root, name, abbreviation)));
}
