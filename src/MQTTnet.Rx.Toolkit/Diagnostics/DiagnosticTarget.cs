// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Describes the network endpoint that client options lead to.</summary>
/// <param name="Host">The host name or address of the first network connection, which is the proxy when one is used.</param>
/// <param name="Port">The TCP port.</param>
/// <param name="AddressFamily">The address family the client can use, or <see cref="AddressFamily.Unspecified"/>.</param>
internal sealed record DiagnosticTarget(string Host, int Port, AddressFamily AddressFamily)
{
    /// <summary>The scheme prefix of an encrypted WebSocket.</summary>
    private const string SecureScheme = "wss://";

    /// <summary>The scheme prefix of an unencrypted WebSocket.</summary>
    private const string PlainScheme = "ws://";

    /// <summary>Gets the address of the WebSocket without its query, or null for a TCP connection.</summary>
    internal string? Address { get; init; }

    /// <summary>Gets a value indicating whether the connection goes through an HTTP proxy.</summary>
    internal bool IsProxied { get; init; }

    /// <summary>Gets the TLS settings, or null when the connection is not encrypted.</summary>
    internal MqttClientTlsOptions? Tls { get; init; }

    /// <summary>Gets the name that the server certificate must contain.</summary>
    internal string TlsHost { get; init; } = string.Empty;

    /// <summary>Reads the endpoint of client options.</summary>
    /// <param name="options">The client options.</param>
    /// <returns>The endpoint.</returns>
    internal static DiagnosticTarget From(MqttClientOptions options)
    {
        if (options.ChannelOptions is MqttClientWebSocketOptions webSocket)
        {
            return FromWebSocket(webSocket);
        }

        var tcp = (MqttClientTcpOptions)options.ChannelOptions;
        var tls = tcp.TlsOptions.UseTls ? tcp.TlsOptions : null;
        var tlsHost = tls?.TargetHost ?? string.Empty;
        if (tcp.RemoteEndpoint is IPEndPoint address)
        {
            return new(address.Address.ToString(), address.Port, AddressFamily.Unspecified) { Tls = tls, TlsHost = tlsHost };
        }

        var name = (DnsEndPoint)tcp.RemoteEndpoint;

        // The endpoint limits the DNS request, and the socket limits the connection unless it supports both families.
        var family = tcp is { AddressFamily: AddressFamily.InterNetworkV6, DualMode: true } ? AddressFamily.Unspecified : tcp.AddressFamily;
        family = name.AddressFamily == AddressFamily.Unspecified ? family : name.AddressFamily;
        return new(name.Host, name.Port, family) { Tls = tls, TlsHost = tlsHost.Length == 0 ? name.Host : tlsHost };
    }

    /// <summary>Reads the endpoint of a WebSocket connection.</summary>
    /// <param name="options">The WebSocket options.</param>
    /// <returns>The endpoint.</returns>
    private static DiagnosticTarget FromWebSocket(MqttClientWebSocketOptions options)
    {
        var text = options.Uri;
        if (!text.StartsWith(PlainScheme, StringComparison.OrdinalIgnoreCase) && !text.StartsWith(SecureScheme, StringComparison.OrdinalIgnoreCase))
        {
            // MQTTnet completes an address without a scheme in the same way.
            text = (options.TlsOptions is { UseTls: true } ? SecureScheme : PlainScheme) + text;
        }

        var uri = new Uri(text);
        var proxy = FindProxy(options, uri);
        var isSecure = uri.Scheme == Uri.UriSchemeWss;
        var hop = proxy ?? uri;
        return new(hop.IdnHost, hop.Port, AddressFamily.Unspecified)
        {
            Address = uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped),
            IsProxied = proxy is not null,
            Tls = isSecure ? options.TlsOptions ?? new() : null,
            TlsHost = uri.IdnHost,
        };
    }

    /// <summary>Finds the proxy used for an address: the configured one, or the proxy of the system.</summary>
    /// <param name="options">The WebSocket options.</param>
    /// <param name="uri">The address.</param>
    /// <returns>The proxy address, or null for a direct connection.</returns>
    private static Uri? FindProxy(MqttClientWebSocketOptions options, Uri uri)
    {
        var proxy = options.ProxyOptions is { } settings
            ? new WebProxy(settings.Address, settings.BypassOnLocal, settings.BypassList)
            : HttpClient.DefaultProxy;
        return proxy.IsBypassed(uri) ? null : proxy.GetProxy(uri);
    }
}
