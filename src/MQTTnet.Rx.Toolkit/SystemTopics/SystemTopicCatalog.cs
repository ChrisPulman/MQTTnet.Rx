// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.SystemTopics;

/// <summary>Explains the system topics of Mosquitto, EMQX and HiveMQ, and derives a name for the topics of other brokers.</summary>
internal static class SystemTopicCatalog
{
    /// <summary>The start of every system topic.</summary>
    internal const string Prefix = "$SYS/";

    /// <summary>The start of the topics of one EMQX node.</summary>
    private const string NodePrefix = "brokers/";

    /// <summary>The start of the topics of the other brokers.</summary>
    private const string BrokerPrefix = "broker/";

    /// <summary>The start of the averages of Mosquitto.</summary>
    private const string LoadPrefix = "load/";

    /// <summary>The start of the bridge states of Mosquitto.</summary>
    private const string BridgePrefix = "connection/";

    /// <summary>The end of the bridge states of Mosquitto.</summary>
    private const string BridgeSuffix = "/state";

    /// <summary>The start of the client events of EMQX.</summary>
    private const string ClientPrefix = "clients/";

    /// <summary>Stores the group of topics by their first level.</summary>
    private static readonly FrozenDictionary<string, SystemMetricGroup> Groups = new Dictionary<string, SystemMetricGroup>(StringComparer.Ordinal)
    {
        ["alarms"] = SystemMetricGroup.Broker,
        ["bytes"] = SystemMetricGroup.Traffic,
        ["channels"] = SystemMetricGroup.Clients,
        ["client"] = SystemMetricGroup.Clients,
        ["clients"] = SystemMetricGroup.Clients,
        ["connections"] = SystemMetricGroup.Clients,
        ["delivery"] = SystemMetricGroup.Messages,
        ["heap"] = SystemMetricGroup.Broker,
        ["live_connections"] = SystemMetricGroup.Clients,
        ["messages"] = SystemMetricGroup.Messages,
        ["packets"] = SystemMetricGroup.Traffic,
        ["publish"] = SystemMetricGroup.Messages,
        ["retained"] = SystemMetricGroup.Messages,
        ["retained messages"] = SystemMetricGroup.Messages,
        ["routes"] = SystemMetricGroup.Subscriptions,
        ["session"] = SystemMetricGroup.Clients,
        ["sessions"] = SystemMetricGroup.Clients,
        ["shared_subscriptions"] = SystemMetricGroup.Subscriptions,
        ["store"] = SystemMetricGroup.Messages,
        ["suboptions"] = SystemMetricGroup.Subscriptions,
        ["subscribers"] = SystemMetricGroup.Subscriptions,
        ["subscriptions"] = SystemMetricGroup.Subscriptions,
        ["sysmon"] = SystemMetricGroup.Broker,
        ["topics"] = SystemMetricGroup.Subscriptions,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Stores the topics whose name or unit cannot be derived from their levels.</summary>
    private static readonly FrozenDictionary<string, SystemMetricDefinition> Known = new Dictionary<string, SystemMetricDefinition>(StringComparer.Ordinal)
    {
        ["brokers"] = new(SystemMetricGroup.Broker, "Cluster nodes", SystemMetricUnit.Count),
        ["bytes/received"] = new(SystemMetricGroup.Traffic, "Bytes received", SystemMetricUnit.Bytes),
        ["bytes/sent"] = new(SystemMetricGroup.Traffic, "Bytes sent", SystemMetricUnit.Bytes),
        ["clients/active"] = new(SystemMetricGroup.Clients, "Clients connected", SystemMetricUnit.Count),
        ["clients/disconnected"] = new(SystemMetricGroup.Clients, "Offline sessions", SystemMetricUnit.Count),
        ["clients/expired"] = new(SystemMetricGroup.Clients, "Sessions expired", SystemMetricUnit.Count),
        ["clients/inactive"] = new(SystemMetricGroup.Clients, "Offline sessions", SystemMetricUnit.Count),
        ["clients/maximum"] = new(SystemMetricGroup.Clients, "Most clients at once", SystemMetricUnit.Count),
        ["connections/count"] = new(SystemMetricGroup.Clients, "Clients connected", SystemMetricUnit.Count),
        ["connections/max"] = new(SystemMetricGroup.Clients, "Most clients at once", SystemMetricUnit.Count),
        ["datetime"] = new(SystemMetricGroup.Broker, "Broker time", SystemMetricUnit.Count),
        ["heap/current"] = new(SystemMetricGroup.Broker, "Memory in use", SystemMetricUnit.Bytes),
        ["heap/current size"] = new(SystemMetricGroup.Broker, "Memory in use", SystemMetricUnit.Bytes),
        ["heap/maximum"] = new(SystemMetricGroup.Broker, "Most memory in use", SystemMetricUnit.Bytes),
        ["heap/maximum size"] = new(SystemMetricGroup.Broker, "Most memory in use", SystemMetricUnit.Bytes),
        ["load/bytes/received"] = new(SystemMetricGroup.Traffic, "Bytes received", SystemMetricUnit.Bytes),
        ["load/bytes/sent"] = new(SystemMetricGroup.Traffic, "Bytes sent", SystemMetricUnit.Bytes),
        ["messages/inflight"] = new(SystemMetricGroup.Messages, "Messages in flight", SystemMetricUnit.Count),
        ["messages/publish/dropped"] = new(SystemMetricGroup.Messages, "Published messages dropped", SystemMetricUnit.Count),
        ["messages/publish/received"] = new(SystemMetricGroup.Messages, "Published messages received", SystemMetricUnit.Count),
        ["messages/publish/sent"] = new(SystemMetricGroup.Messages, "Published messages sent", SystemMetricUnit.Count),
        ["messages/received"] = new(SystemMetricGroup.Traffic, "Control packets received", SystemMetricUnit.Count),
        ["messages/retained/count"] = new(SystemMetricGroup.Messages, "Retained messages", SystemMetricUnit.Count),
        ["messages/sent"] = new(SystemMetricGroup.Traffic, "Control packets sent", SystemMetricUnit.Count),
        ["messages/stored"] = new(SystemMetricGroup.Messages, "Messages in the store", SystemMetricUnit.Count),
        ["packet/out/bytes"] = new(SystemMetricGroup.Traffic, "Size of the packets waiting to be sent", SystemMetricUnit.Bytes),
        ["packet/out/count"] = new(SystemMetricGroup.Traffic, "Packets waiting to be sent", SystemMetricUnit.Count),
        ["publish/bytes/received"] = new(SystemMetricGroup.Traffic, "Payload bytes received", SystemMetricUnit.Bytes),
        ["publish/bytes/sent"] = new(SystemMetricGroup.Traffic, "Payload bytes sent", SystemMetricUnit.Bytes),
        ["publish/messages/dropped"] = new(SystemMetricGroup.Messages, "Published messages dropped", SystemMetricUnit.Count),
        ["publish/messages/received"] = new(SystemMetricGroup.Messages, "Published messages received", SystemMetricUnit.Count),
        ["publish/messages/sent"] = new(SystemMetricGroup.Messages, "Published messages sent", SystemMetricUnit.Count),
        ["retained messages/count"] = new(SystemMetricGroup.Messages, "Retained messages", SystemMetricUnit.Count),
        ["retained/count"] = new(SystemMetricGroup.Messages, "Retained messages", SystemMetricUnit.Count),
        ["shared_subscriptions/count"] = new(SystemMetricGroup.Subscriptions, "Shared subscriptions", SystemMetricUnit.Count),
        ["store/messages/bytes"] = new(SystemMetricGroup.Messages, "Size of the message store", SystemMetricUnit.Bytes),
        ["store/messages/count"] = new(SystemMetricGroup.Messages, "Messages in the store", SystemMetricUnit.Count),
        ["subscriptions/count"] = new(SystemMetricGroup.Subscriptions, "Subscriptions", SystemMetricUnit.Count),
        ["subscriptions/shared/count"] = new(SystemMetricGroup.Subscriptions, "Shared subscriptions", SystemMetricUnit.Count),
        ["sysdescr"] = new(SystemMetricGroup.Broker, "Broker software", SystemMetricUnit.Count),
        ["time"] = new(SystemMetricGroup.Broker, "Broker time", SystemMetricUnit.Count),
        ["timestamp"] = new(SystemMetricGroup.Broker, "Build time", SystemMetricUnit.Count),
        ["topics/count"] = new(SystemMetricGroup.Subscriptions, "Topics with a subscriber", SystemMetricUnit.Count),
        ["uptime"] = new(SystemMetricGroup.Broker, "Uptime", SystemMetricUnit.Seconds),
        ["version"] = new(SystemMetricGroup.Broker, "Broker version", SystemMetricUnit.Count),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Stores the topics of EMQX that differ from the topics with the same levels of other brokers.</summary>
    private static readonly FrozenDictionary<string, SystemMetricDefinition> KnownOfNode = new Dictionary<string, SystemMetricDefinition>(StringComparer.Ordinal)
    {
        ["messages/dropped"] = Known["publish/messages/dropped"],
        ["messages/received"] = Known["publish/messages/received"],
        ["messages/sent"] = Known["publish/messages/sent"],
        ["uptime"] = Known["uptime"] with { Unit = SystemMetricUnit.Milliseconds },
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Stores the endings of the averages of Mosquitto.</summary>
    private static readonly (string Suffix, string Text)[] Windows =
    [
        ("/1min", "per minute, average of 1 minute"),
        ("/5min", "per minute, average of 5 minutes"),
        ("/15min", "per minute, average of 15 minutes"),
    ];

    /// <summary>Explains a system topic.</summary>
    /// <param name="topic">The topic, which starts with <see cref="Prefix"/>.</param>
    /// <returns>The meaning of the topic.</returns>
    internal static SystemMetricDefinition Describe(string topic)
    {
        var path = GetPath(topic, out var isNode);
        if ((isNode && KnownOfNode.TryGetValue(path, out var definition)) || Known.TryGetValue(path, out definition))
        {
            return definition;
        }

        if (path.StartsWith(BridgePrefix, StringComparison.Ordinal) && path.EndsWith(BridgeSuffix, StringComparison.Ordinal))
        {
            return new(SystemMetricGroup.Bridges, $"Bridge {path[BridgePrefix.Length..^BridgeSuffix.Length]}", SystemMetricUnit.ConnectionState);
        }

        return path.StartsWith(LoadPrefix, StringComparison.Ordinal) && DescribeAverage(path[LoadPrefix.Length..]) is { } average
            ? average
            : new(Groups.GetValueOrDefault(path.Split('/')[0], SystemMetricGroup.Other), Humanize(path), SystemMetricUnit.Count);
    }

    /// <summary>Recognizes the topics on which EMQX reports each connected and disconnected client.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="summary">The topic with a wildcard in place of the client identifier.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <returns><see langword="true"/> for a client event. One entry then stands for all clients.</returns>
    internal static bool TryGetClientEvent(string topic, out string summary, out string clientId)
    {
        summary = string.Empty;
        clientId = string.Empty;
        var path = GetPath(topic, out var isNode);
        if (!isNode || !path.StartsWith(ClientPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var end = path.LastIndexOf('/');
        if (end < ClientPrefix.Length || path[end..] is not ("/connected" or "/disconnected"))
        {
            return false;
        }

        clientId = path[ClientPrefix.Length..end];
        summary = $"{topic[..^(path.Length - ClientPrefix.Length)]}+{path[end..]}";
        return true;
    }

    /// <summary>Explains an average of Mosquitto.</summary>
    /// <param name="path">The levels after the load level.</param>
    /// <returns>The meaning, or null for an unknown time span.</returns>
    private static SystemMetricDefinition? DescribeAverage(string path)
    {
        foreach (var (suffix, text) in Windows)
        {
            if (!path.EndsWith(suffix, StringComparison.Ordinal))
            {
                continue;
            }

            var unit = path.StartsWith("bytes/", StringComparison.Ordinal) ? SystemMetricUnit.Bytes : SystemMetricUnit.Count;
            return new(SystemMetricGroup.Load, $"{Humanize(path[..^suffix.Length])} {text}", unit);
        }

        return null;
    }

    /// <summary>Removes the levels that only identify the broker.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="isNode">Whether the topic belongs to an EMQX node.</param>
    /// <returns>The levels that identify the metric.</returns>
    private static string GetPath(string topic, out bool isNode)
    {
        var path = topic[Prefix.Length..];
        isNode = path.StartsWith(NodePrefix, StringComparison.Ordinal);
        if (!isNode)
        {
            return path.StartsWith(BrokerPrefix, StringComparison.Ordinal) ? path[BrokerPrefix.Length..] : path;
        }

        path = path[NodePrefix.Length..];
        path = path[(path.IndexOf('/') + 1)..];
        foreach (var section in (ReadOnlySpan<string>)["stats/", "metrics/"])
        {
            if (path.StartsWith(section, StringComparison.Ordinal))
            {
                return path[section.Length..];
            }
        }

        return path;
    }

    /// <summary>Turns topic levels into words.</summary>
    /// <param name="path">The topic levels.</param>
    /// <returns>The words, starting with a capital letter.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Humanize(string path) => path.Length == 0
        ? path
        : $"{char.ToUpperInvariant(path[0])}{path[1..].Replace('/', ' ').Replace('_', ' ')}";
}
