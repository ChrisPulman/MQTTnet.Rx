// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Describes a port to check.</summary>
/// <param name="Port">The TCP port.</param>
/// <param name="Transport">The expected transport.</param>
internal sealed record ProbePort(int Port, ProbeTransport Transport)
{
    /// <summary>The usual ports of MQTT brokers.</summary>
    internal const string UsualPorts = "1883, 8883/tls, 8083/ws, 8084/wss, 9001/ws";

    /// <summary>Limits the number of ports of one scan.</summary>
    private const int MaximumPorts = 16;

    /// <summary>Reads a list of ports. A suffix names the transport: 8883/tls, 8083/ws or 8084/wss.</summary>
    /// <param name="text">The list, separated by commas, semicolons or spaces.</param>
    /// <returns>The ports without repetitions.</returns>
    /// <exception cref="FormatException">The list is empty, too long or contains an invalid port.</exception>
    internal static List<ProbePort> Parse(string text)
    {
        List<ProbePort> ports = [];
        foreach (var part in HostList.Split(text))
        {
            var port = ParsePort(part);
            if (!ports.Contains(port))
            {
                ports.Add(port);
            }
        }

        return ports.Count is > 0 and <= MaximumPorts
            ? ports
            : throw new FormatException($"Enter 1 to {MaximumPorts} ports, for example {UsualPorts}.");
    }

    /// <summary>Reads one port.</summary>
    /// <param name="text">The port with an optional transport.</param>
    /// <returns>The port.</returns>
    /// <exception cref="FormatException">The text is not a port.</exception>
    private static ProbePort ParsePort(string text)
    {
        var separator = text.IndexOf('/', StringComparison.Ordinal);
        var number = separator < 0 ? text : text[..separator];
        ProbeTransport? transport = (separator < 0 ? string.Empty : text[separator..].ToUpperInvariant()) switch
        {
            "" or "/TCP" => ProbeTransport.Tcp,
            "/TLS" => ProbeTransport.Tls,
            "/WS" => ProbeTransport.WebSocket,
            "/WSS" => ProbeTransport.SecureWebSocket,
            _ => null,
        };
        return transport is { } known && int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and <= IPEndPoint.MaxPort
            ? new(port, known)
            : throw new FormatException($"'{text}' is not a port. Use a number from 1 to {IPEndPoint.MaxPort}, optionally followed by /tls, /ws or /wss.");
    }
}
