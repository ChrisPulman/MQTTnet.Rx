// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Reads the topics of Sparkplug B: spBv1.0/group/type/node[/device], and the state of host applications.</summary>
/// <param name="store">Receives the devices.</param>
internal sealed class SparkplugReader(DeviceStore store)
{
    /// <summary>The first topic level.</summary>
    internal const string Namespace = "spBv1.0";

    /// <summary>The topic level of host applications.</summary>
    internal const string HostLevel = "STATE";

    /// <summary>The name of the convention.</summary>
    private const string Protocol = "Sparkplug B";

    /// <summary>The start of the note about an unusable payload.</summary>
    private const string DamagedNote = "The payload is damaged: ";

    /// <summary>Stores what the messages of each edge node or device refer to.</summary>
    private readonly Dictionary<string, SparkplugSession> _sessions = [with(StringComparer.Ordinal)];

    /// <summary>Forgets everything.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Clear() => _sessions.Clear();

    /// <summary>Reads a message.</summary>
    /// <param name="message">The message.</param>
    internal void Read(DeviceMessage message)
    {
        switch (message.Levels)
        {
            case [HostLevel, _] or [Namespace, HostLevel, _]:
            {
                ReadHost(message, message.Levels[^1]);
                break;
            }

            case [Namespace, var group, var type, var node]:
            {
                ReadNode(message, type, $"{group}/{node}", null);
                break;
            }

            case [Namespace, var group, var type, var node, var device]:
            {
                ReadNode(message, type, $"{group}/{node}", $"{group}/{node}/{device}");
                break;
            }
        }
    }

    /// <summary>Creates the topic on which an edge node or a device sends new values.</summary>
    /// <param name="levels">The levels of the topic of any message.</param>
    /// <returns>The topic.</returns>
    private static string GetDataTopic(string[] levels)
    {
        const int typeLevel = 2;
        string[] data = [.. levels];
        data[typeLevel] = data[typeLevel].StartsWith('N') ? "NDATA" : "DDATA";
        return string.Join('/', data);
    }

    /// <summary>Creates the key of an edge node or a device.</summary>
    /// <param name="name">The group, the edge node and the device.</param>
    /// <returns>The key.</returns>
    private static string GetKey(string name) => $"{Protocol} {name}";

    /// <summary>Determines whether an edge node or a device has sent a message.</summary>
    /// <param name="type">The message type.</param>
    /// <returns><see langword="false"/> for commands and unknown types.</returns>
    private static bool IsReport(string type) => type is "NBIRTH" or "NDATA" or "NDEATH" or "DBIRTH" or "DDATA" or "DDEATH";

    /// <summary>Reads the state of a host application. Earlier versions send a text instead of an object.</summary>
    /// <param name="message">The message.</param>
    /// <param name="host">The name of the host application.</param>
    private void ReadHost(DeviceMessage message, string host)
    {
        if (store.GetOrAdd(GetKey($"{HostLevel} {host}"), Protocol, host, message) is not { } device)
        {
            return;
        }

        device.Model = "Host application";
        var online = JsonText.Find(JsonText.Parse(message.Payload), "online").ValueKind;
        device.Status = message.Text switch
        {
            "ONLINE" => DeviceStatus.Online,
            "OFFLINE" => DeviceStatus.Offline,
            _ when online == JsonValueKind.True => DeviceStatus.Online,
            _ when online == JsonValueKind.False => DeviceStatus.Offline,
            _ => DeviceStatus.Unknown,
        };
    }

    /// <summary>Reads a message of an edge node or one of its devices.</summary>
    /// <param name="message">The message.</param>
    /// <param name="type">The message type.</param>
    /// <param name="node">The group and the edge node.</param>
    /// <param name="device">The group, the edge node and the device, or null for the edge node.</param>
    private void ReadNode(DeviceMessage message, string type, string node, string? device)
    {
        // Commands are sent to devices and do not show that they exist.
        if (!IsReport(type))
        {
            return;
        }

        var name = device ?? node;
        if (store.GetOrAdd(GetKey(name), Protocol, name, message) is not { } item)
        {
            return;
        }

        item.Model = device is null ? "Edge node" : "Device";
        try
        {
            var payload = SparkplugPayload.Read(message.Payload);
            if (type == "NDEATH")
            {
                End(item, GetSession(item.Key).IsOutdated(payload));
            }
            else
            {
                Apply(GetDataTopic(message.Levels), type, payload, item, GetKey(node));
            }
        }
        catch (FormatException exception)
        {
            item.Note = DamagedNote + exception.Message;
        }
    }

    /// <summary>Applies a payload.</summary>
    /// <param name="topic">The topic of new values.</param>
    /// <param name="type">The message type.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="device">The edge node or the device.</param>
    /// <param name="nodeKey">The key of the edge node.</param>
    private void Apply(string topic, string type, SparkplugPayload payload, Device device, string nodeKey)
    {
        var session = GetSession(device.Key);
        var node = GetSession(nodeKey);
        var isBirth = type is "NBIRTH" or "DBIRTH";
        if ((isBirth && !session.Begin(payload)) || !node.Track(payload.Sequence))
        {
            return;
        }

        if (isBirth)
        {
            // The devices of an edge node send a birth of their own after the birth of the edge node.
            SetDeviceStatus(device.Key, DeviceStatus.Unknown);
            device.Entities.Clear();
            payload.Metrics.ForEach(session.Learn);
        }

        foreach (var item in payload.Metrics)
        {
            var metric = session.Resolve(item);
            _ = store.Set(device, new(metric.Name, metric.Name, metric.DataType.ToString(), string.Empty, topic, metric.Format()));
        }

        device.Status = type is "DDEATH" ? DeviceStatus.Offline : DeviceStatus.Online;
        device.Note = session.IsBorn ? string.Empty : "The birth was not received. Names and data types can be missing until the device sends it again.";
        ReportLost(nodeKey, node.LostCount);
    }

    /// <summary>Marks an edge node and its devices as not reachable.</summary>
    /// <param name="device">The edge node.</param>
    /// <param name="isOutdated">Whether the message belongs to an earlier session.</param>
    private void End(Device device, bool isOutdated)
    {
        // The broker can send the last will of an old connection after the birth of the new one.
        if (isOutdated)
        {
            device.Note = "A last will of an earlier session was ignored.";
            return;
        }

        device.Status = DeviceStatus.Offline;
        SetDeviceStatus(device.Key, DeviceStatus.Offline);
    }

    /// <summary>Finds or adds what the messages of an edge node or a device refer to.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The session.</returns>
    private SparkplugSession GetSession(string key)
    {
        ref var session = ref CollectionsMarshal.GetValueRefOrAddDefault(_sessions, key, out _);
        return session ??= new();
    }

    /// <summary>Shows on the edge node that messages were lost.</summary>
    /// <param name="nodeKey">The key of the edge node.</param>
    /// <param name="count">The number of lost messages.</param>
    private void ReportLost(string nodeKey, int count)
    {
        if (count == 0 || store.Find(nodeKey) is not { } node)
        {
            return;
        }

        node.Note = string.Create(CultureInfo.InvariantCulture, $"Lost messages: {count} (gaps in the sequence)");
        store.Touch(node);
    }

    /// <summary>Sets the state of the devices of an edge node.</summary>
    /// <param name="nodeKey">The key of the edge node.</param>
    /// <param name="status">The state.</param>
    private void SetDeviceStatus(string nodeKey, DeviceStatus status)
    {
        foreach (var key in _sessions.Keys)
        {
            if (!key.StartsWith($"{nodeKey}/", StringComparison.Ordinal) || store.Find(key) is not { } device)
            {
                continue;
            }

            device.Status = status;
            store.Touch(device);
        }
    }
}
