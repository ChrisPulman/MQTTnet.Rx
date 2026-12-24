// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Maps the TCP and WebSocket settings.</summary>
internal sealed partial class ConnectionOptionsViewModel
{
    /// <summary>Gets a value indicating whether the client connects through a WebSocket.</summary>
    private bool UsesWebSocket => TransportMode switch
    {
        MqttTransportMode.WebSocket => true,
        MqttTransportMode.Uri => ConnectionUri.StartsWith("ws", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    /// <summary>Configures transport-specific MQTT client options.</summary>
    /// <param name="builder">The client options builder.</param>
    private void ConfigureTransport(MqttClientOptionsBuilder builder)
    {
        if (TransportMode == MqttTransportMode.WebSocket)
        {
            ConfigureWebSocketTransport(builder);
            return;
        }

        if (TransportMode == MqttTransportMode.Uri)
        {
            _ = builder.WithConnectionUri(new Uri(ConnectionUri));
            return;
        }

        _ = builder.WithTcpServer(Host, Port);
    }

    /// <summary>Configures advanced TCP channel options after the MQTTnet builder creates the endpoint.</summary>
    /// <param name="options">The built MQTT client options to adjust.</param>
    private void ConfigureBuiltTcpOptions(MqttClientOptions options)
    {
        if (TransportMode != MqttTransportMode.Tcp || options.ChannelOptions is not MqttClientTcpOptions tcpOptions)
        {
            return;
        }

        if (IPAddress.TryParse(Host, out var address))
        {
            tcpOptions.RemoteEndpoint = new IPEndPoint(address, Port);
            tcpOptions.AddressFamily = address.AddressFamily;
        }
        else
        {
            var addressFamily = GetTcpAddressFamily();
            tcpOptions.RemoteEndpoint = new DnsEndPoint(Host, Port, addressFamily);
            tcpOptions.AddressFamily = addressFamily;
        }

        if (TcpAddressFamily != AddressFamily.Unspecified)
        {
            tcpOptions.AddressFamily = TcpAddressFamily;
        }

        tcpOptions.ProtocolType = TcpProtocolType;
        tcpOptions.NoDelay = TcpNoDelay;
        tcpOptions.BufferSize = TcpBufferSize;
        if (TcpUseLinger)
        {
            tcpOptions.LingerState = new(TcpLingerEnabled, TcpLingerTimeSeconds);
        }

        if (tcpOptions.AddressFamily == AddressFamily.InterNetworkV6)
        {
            tcpOptions.DualMode = TcpDualMode;
        }

        if (!string.IsNullOrWhiteSpace(TcpLocalAddress))
        {
            tcpOptions.LocalEndpoint = new IPEndPoint(IPAddress.Parse(TcpLocalAddress), TcpLocalPort);
        }
    }

    /// <summary>Gets a concrete TCP address family for DNS endpoints.</summary>
    /// <returns>The configured TCP address family, or IPv4 when no explicit family is selected.</returns>
    private AddressFamily GetTcpAddressFamily() =>
        TcpAddressFamily == AddressFamily.Unspecified ? AddressFamily.InterNetwork : TcpAddressFamily;

    /// <summary>Configures WebSocket transport options.</summary>
    /// <param name="builder">The client options builder.</param>
    private void ConfigureWebSocketTransport(MqttClientOptionsBuilder builder) => _ = builder.WithWebSocketServer(options =>
        {
            _ = options
                .WithUri(WebSocketUri)
                .WithKeepAliveInterval(TimeSpan.FromSeconds(Math.Max(0, WebSocketKeepAliveSeconds)))
                .WithUseDefaultCredentials(WebSocketUseDefaultCredentials);

            ConfigureWebSocketCredentials(options);
            ConfigureWebSocketMetadata(options);
            ConfigureWebSocketProxy(options);
            ConfigureWebSocketCookies(options);
            ConfigureWebSocketDeflate(options);
            WebSocketOptionsConfigurator?.Invoke(options);
        });

    /// <summary>Configures WebSocket endpoint credentials.</summary>
    /// <param name="options">The WebSocket options to configure.</param>
    private void ConfigureWebSocketCredentials(MqttClientWebSocketOptionsBuilder options)
    {
        if (string.IsNullOrWhiteSpace(WebSocketCredentialUsername))
        {
            return;
        }

        _ = options.WithCookieContainer(new NetworkCredential(
            WebSocketCredentialUsername,
            WebSocketCredentialPassword,
            WebSocketCredentialDomain));
    }

    /// <summary>Configures WebSocket headers and subprotocol metadata.</summary>
    /// <param name="options">The WebSocket options to configure.</param>
    private void ConfigureWebSocketMetadata(MqttClientWebSocketOptionsBuilder options)
    {
        var subProtocols = MqttOptionTextParser.SplitList(WebSocketSubProtocols);
        if (subProtocols.Count > 0)
        {
            _ = options.WithSubProtocols(subProtocols);
        }

        var headers = MqttOptionTextParser.ParseHeaders(WebSocketHeaders);
        if (headers.Count > 0)
        {
            _ = options.WithRequestHeaders(headers);
        }
    }

    /// <summary>Configures WebSocket cookies.</summary>
    /// <param name="options">The WebSocket options to configure.</param>
    private void ConfigureWebSocketCookies(MqttClientWebSocketOptionsBuilder options)
    {
        var cookies = MqttOptionTextParser.ParseCookies(WebSocketCookies, new(WebSocketUri));
        if (cookies.Count > 0)
        {
            _ = options.WithCookieContainer(cookies);
        }
    }

    /// <summary>Configures WebSocket deflate options.</summary>
    /// <param name="options">The WebSocket options to configure.</param>
    private void ConfigureWebSocketDeflate(MqttClientWebSocketOptionsBuilder options)
    {
        if (!UseWebSocketDeflate)
        {
            return;
        }

        ConnectionOptionHelpers.ValidateWebSocketDeflateWindowBits(WebSocketDeflateClientMaxWindowBits, nameof(WebSocketDeflateClientMaxWindowBits));
        ConnectionOptionHelpers.ValidateWebSocketDeflateWindowBits(WebSocketDeflateServerMaxWindowBits, nameof(WebSocketDeflateServerMaxWindowBits));
        _ = options.WithDangerousDeflateOptions(new()
        {
            ClientContextTakeover = WebSocketDeflateClientContextTakeover,
            ClientMaxWindowBits = WebSocketDeflateClientMaxWindowBits,
            ServerContextTakeover = WebSocketDeflateServerContextTakeover,
            ServerMaxWindowBits = WebSocketDeflateServerMaxWindowBits,
        });
    }

    /// <summary>Configures WebSocket proxy options.</summary>
    /// <param name="options">The WebSocket options to configure.</param>
    private void ConfigureWebSocketProxy(MqttClientWebSocketOptionsBuilder options)
    {
        if (string.IsNullOrWhiteSpace(WebSocketProxyAddress))
        {
            return;
        }

        _ = options.WithProxyOptions(proxy =>
        {
            _ = proxy
                .WithAddress(WebSocketProxyAddress)
                .WithUsername(WebSocketProxyUsername)
                .WithPassword(WebSocketProxyPassword)
                .WithDomain(WebSocketProxyDomain)
                .WithBypassOnLocal(WebSocketProxyBypassOnLocal)
                .WithUseDefaultCredentials(WebSocketProxyUseDefaultCredentials);

            var bypassList = MqttOptionTextParser.SplitEntries(WebSocketProxyBypassList);
            if (bypassList.Count > 0)
            {
                _ = proxy.WithBypassList(bypassList);
            }
        });
    }
}
