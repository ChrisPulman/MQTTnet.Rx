// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Describes a broker found in the network.</summary>
/// <param name="Host">The host name or address.</param>
/// <param name="Port">The TCP port.</param>
/// <param name="Transport">The transport.</param>
/// <param name="Name">The announced name, or an empty string.</param>
/// <param name="Source">How the broker was found.</param>
/// <param name="Detail">The announced properties or the answer to CONNECT.</param>
internal sealed record DiscoveredBroker(string Host, int Port, ProbeTransport Transport, string Name, string Source, string Detail)
{
    /// <summary>The path used for WebSockets.</summary>
    private const string WebSocketPath = "/mqtt";

    /// <summary>Gets a value indicating whether the connection is encrypted.</summary>
    internal bool IsSecure => Transport is ProbeTransport.Tls or ProbeTransport.SecureWebSocket;

    /// <summary>Gets a value indicating whether the broker is reached through a WebSocket.</summary>
    internal bool IsWebSocket => Transport is ProbeTransport.WebSocket or ProbeTransport.SecureWebSocket;

    /// <summary>Gets the WebSocket address with the path that most brokers use.</summary>
    internal string WebSocketUri => new UriBuilder(IsSecure ? Uri.UriSchemeWss : Uri.UriSchemeWs, Host, Port, WebSocketPath).Uri.ToString();

    /// <summary>Determines whether two entries describe the same endpoint.</summary>
    /// <param name="other">The other entry.</param>
    /// <returns><see langword="true"/> for the same endpoint.</returns>
    internal bool IsSameEndpoint(DiscoveredBroker other) =>
        Port == other.Port && Transport == other.Transport && string.Equals(Host, other.Host, StringComparison.OrdinalIgnoreCase);

    /// <summary>Adds what an earlier search found about the same endpoint.</summary>
    /// <param name="earlier">The earlier entry.</param>
    /// <returns>The combined entry.</returns>
    internal DiscoveredBroker Merge(DiscoveredBroker earlier) => Source == earlier.Source
        ? this
        : this with
        {
            Name = Name.Length == 0 ? earlier.Name : Name,
            Source = $"{earlier.Source}, {Source}",
            Detail = $"{Detail} {earlier.Detail}".Trim(),
        };
}
