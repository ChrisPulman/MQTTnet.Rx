// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Reads the discovery topics of Tasmota: tasmota/discovery/address/config.</summary>
internal static class TasmotaReader
{
    /// <summary>The index of the status prefix in the prefix list of a device.</summary>
    private const int StatusPrefix = 1;

    /// <summary>The index of the telemetry prefix in the prefix list of a device.</summary>
    private const int TelemetryPrefix = 2;

    /// <summary>Reads a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="store">Receives the device.</param>
    internal static void Read(DeviceMessage message, DeviceStore store)
    {
        if (message.Levels is not [_, "discovery", var address, "config"])
        {
            return;
        }

        if (message.Payload.Length == 0)
        {
            store.Remove(message.Topic);
            return;
        }

        if (store.GetOrAdd($"Tasmota {address}", "Tasmota", address, message) is not { } device)
        {
            return;
        }

        var json = JsonText.Parse(message.Payload);
        device.Name = JsonText.Choose(JsonText.Get(json, "dn"), address);
        device.Model = JsonText.Join(JsonText.Get(json, "md"), JsonText.Get(json, "sw"));
        device.Note = json.ValueKind == JsonValueKind.Undefined ? "The configuration is not a JSON object." : $"IP address {JsonText.Get(json, "ip")}";
        var telemetry = GetTopic(json, TelemetryPrefix, "tele");
        var status = GetTopic(json, StatusPrefix, "stat");
        List<DeviceEntity> entities =
        [
            new("STATE", "State", "telemetry", string.Empty, $"{telemetry}STATE", string.Empty),
            new("SENSOR", "Sensors", "telemetry", string.Empty, $"{telemetry}SENSOR", string.Empty),
        ];
        AddRelays(entities, JsonText.Find(json, "rl"), status);
        var links = entities.ConvertAll(entity => new TopicLink(entity.Topic, device, entity.Id, string.Empty, string.Empty));
        links.Add(new(
            $"{telemetry}LWT",
            device,
            null,
            JsonText.Choose(JsonText.Get(json, "onln"), "Online"),
            JsonText.Choose(JsonText.Get(json, "ofln"), "Offline")));
        store.Replace(message.Topic, device, entities, links);
    }

    /// <summary>Adds the relays. The topic of a single relay has no number.</summary>
    /// <param name="entities">The list to extend.</param>
    /// <param name="relays">The kind of each relay output. Zero means that the output is not used.</param>
    /// <param name="status">The start of the status topics.</param>
    private static void AddRelays(List<DeviceEntity> entities, JsonElement relays, string status)
    {
        if (relays.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        List<string> names = [];
        for (var index = 0; index < relays.GetArrayLength(); index++)
        {
            if (JsonText.ToText(relays[index]) is not ("0" or ""))
            {
                names.Add(string.Create(CultureInfo.InvariantCulture, $"POWER{index + 1}"));
            }
        }

        if (names.Count == 1)
        {
            names[0] = "POWER";
        }

        names.ForEach(name => entities.Add(new(name, name, "relay", string.Empty, status + name, string.Empty)));
    }

    /// <summary>Creates the start of the topics with one of the prefixes.</summary>
    /// <param name="json">The configuration.</param>
    /// <param name="index">The index of the prefix.</param>
    /// <param name="usualPrefix">The prefix of a device that does not name its prefixes.</param>
    /// <returns>The start of the topics, which ends with a slash.</returns>
    private static string GetTopic(JsonElement json, int index, string usualPrefix)
    {
        var prefixes = JsonText.Find(json, "tp");
        var prefix = prefixes.ValueKind == JsonValueKind.Array && prefixes.GetArrayLength() > index ? JsonText.ToText(prefixes[index]) : string.Empty;
        var topic = JsonText.Choose(JsonText.Get(json, "ft"), "%prefix%/%topic%/")
            .Replace("%prefix%", JsonText.Choose(prefix, usualPrefix), StringComparison.Ordinal)
            .Replace("%topic%", JsonText.Get(json, "t"), StringComparison.Ordinal)
            .Replace("%hostname%", JsonText.Get(json, "hn"), StringComparison.Ordinal)
            .Replace("%id%", JsonText.Get(json, "mac"), StringComparison.Ordinal);
        return topic.EndsWith('/') ? topic : $"{topic}/";
    }
}
