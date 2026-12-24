// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Adds up the traffic of all connections since the broker started, including the connections that have ended.</summary>
internal sealed class BrokerTrafficMeter
{
    /// <summary>Protects the connections and the sums.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the connections that are not part of <see cref="_ended"/>. Their counts stay readable after they end.</summary>
    private readonly List<MqttClientStatus> _connections = [];

    /// <summary>Stores the traffic of the connections that have ended.</summary>
    private BrokerTraffic _ended;

    /// <summary>Stores the greatest number of connected clients.</summary>
    private int _maximumClients;

    /// <summary>Gets the connections that can have ended.</summary>
    internal IReadOnlyList<MqttClientStatus> Connections
    {
        get
        {
            lock (_gate)
            {
                return [.. _connections];
            }
        }
    }

    /// <summary>Gets the greatest number of clients that were connected at the same time.</summary>
    internal int MaximumClients
    {
        get
        {
            lock (_gate)
            {
                return _maximumClients;
            }
        }
    }

    /// <summary>Adds a new connection.</summary>
    /// <param name="connected">The connected clients.</param>
    /// <param name="clientId">The client identifier of the new connection.</param>
    internal void Add(IList<MqttClientStatus> connected, string clientId)
    {
        lock (_gate)
        {
            _maximumClients = Math.Max(_maximumClients, connected.Count);
            foreach (var client in connected)
            {
                if (!string.Equals(client.Id, clientId, StringComparison.Ordinal))
                {
                    continue;
                }

                _connections.Add(client);
                return;
            }
        }
    }

    /// <summary>Reads the traffic of all connections.</summary>
    /// <param name="known">The value of <see cref="Connections"/> before <paramref name="connected"/> was read.</param>
    /// <param name="connected">The connected clients.</param>
    /// <returns>The traffic since the broker started.</returns>
    internal BrokerTraffic Read(IReadOnlyList<MqttClientStatus> known, IList<MqttClientStatus> connected)
    {
        var open = new HashSet<(string Id, DateTime ConnectedAt)>(connected.Count);
        foreach (var client in connected)
        {
            _ = open.Add((client.Id, client.ConnectedTimestamp));
        }

        lock (_gate)
        {
            foreach (var client in known)
            {
                if (!open.Contains((client.Id, client.ConnectedTimestamp)) && _connections.Remove(client))
                {
                    _ended += BrokerTraffic.Of(client);
                }
            }

            var total = _ended;
            foreach (var client in _connections)
            {
                total += BrokerTraffic.Of(client);
            }

            return total;
        }
    }
}
