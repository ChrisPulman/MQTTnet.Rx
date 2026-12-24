// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Text;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Turns an exception of a connection step into findings and a hint.</summary>
internal static class DiagnosticFailure
{
    /// <summary>The length of an HTTP status code.</summary>
    private const int StatusLength = 3;

    /// <summary>Stores the hints for socket errors.</summary>
    private static readonly FrozenDictionary<SocketError, string> SocketHints = new Dictionary<SocketError, string>
    {
        [SocketError.AccessDenied] = "A firewall or a security program on this computer blocks the connection.",
        [SocketError.AddressAlreadyInUse] = "The configured local port is in use, probably by the open connection. Set the local port to 0.",
        [SocketError.AddressFamilyNotSupported] = "This computer does not support the address family. Select another one in the transport options.",
        [SocketError.AddressNotAvailable] = "The configured local bind address does not belong to this computer.",
        [SocketError.ConnectionRefused] = "The host is reachable, but no program accepts connections on this port. Check the port and whether the broker is running.",
        [SocketError.ConnectionReset] = "The other side closed the connection. The port may expect TLS, or it may belong to another service.",
        [SocketError.HostNotFound] = "The name is unknown. Check the spelling and the DNS server, or enter the IP address.",
        [SocketError.HostUnreachable] = "No route leads to the host. Check whether it is switched on and in a reachable network.",
        [SocketError.NetworkUnreachable] = "No route leads to the network of the host. Check the network connection or the VPN.",
        [SocketError.NoData] = "The name exists, but has no address. Check the DNS entry.",
        [SocketError.TimedOut] = "The host did not answer. It may be switched off, or a firewall may drop the packets.",
        [SocketError.TryAgain] = "The DNS server did not answer. Check the network connection, or enter the IP address.",
    }.ToFrozenDictionary();

    /// <summary>Stores the hints for HTTP answers to a WebSocket request.</summary>
    private static readonly FrozenDictionary<string, string> StatusHints = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["200"] = "A normal web page answers at this path. Common broker paths are /mqtt and /ws.",
        ["400"] = "The server does not accept the request. Check the path and the subprotocol, which is normally mqtt.",
        ["401"] = "The server requires credentials. Check the WebSocket credentials and headers.",
        ["403"] = "The server refuses access. Check the WebSocket credentials, headers and cookies.",
        ["404"] = "Nothing answers at this path. Common broker paths are /mqtt and /ws.",
        ["407"] = "The proxy requires credentials.",
        ["502"] = "The reverse proxy cannot reach the broker.",
        ["503"] = "The server or the broker behind it is not available.",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Joins the messages of an exception and its causes.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The messages without repetitions.</returns>
    internal static string Describe(Exception exception)
    {
        var text = new StringBuilder(exception.Message);
        for (var cause = exception.InnerException; cause is not null; cause = cause.InnerException)
        {
            if (!text.ToString().Contains(cause.Message, StringComparison.Ordinal))
            {
                _ = text.Append(' ').Append(cause.Message);
            }
        }

        return text.ToString();
    }

    /// <summary>Finds a hint for a failure.</summary>
    /// <param name="stage">The failed step.</param>
    /// <param name="exception">The exception.</param>
    /// <returns>The hint.</returns>
    internal static string FindHint(DiagnosticStage stage, Exception exception)
    {
        for (var cause = exception; cause is not null; cause = cause.InnerException)
        {
            var hint = cause switch
            {
                SocketException socket => SocketHints.GetValueOrDefault(socket.SocketErrorCode),
                AuthenticationException => "The TLS versions or cipher suites of both sides do not match, or the server does not use TLS on this port.",
                WebSocketException when FindStatus(cause.Message) is { } status => StatusHints.GetValueOrDefault(status),
                _ => null,
            };
            if (hint is not null)
            {
                return hint;
            }
        }

        return stage switch
        {
            DiagnosticStage.Dns => "Check the DNS server, or enter the IP address.",
            DiagnosticStage.Tcp => "The host did not answer. It may be switched off, or a firewall may drop the packets.",
            DiagnosticStage.Tls => "The port accepts connections, but does not answer as a TLS server. Check the port: 1883 is normally unencrypted and 8883 encrypted.",
            DiagnosticStage.WebSocket => "The port does not answer as a WebSocket server. Check the port, the path and whether the address starts with ws:// or wss://.",
            DiagnosticStage.Connect => "The port does not answer as an MQTT broker. It may expect TLS, another MQTT version or a client certificate, or belong to another service.",
            DiagnosticStage.Subscribe => "Some brokers close the connection when the access rules do not allow a topic. Check the access rules for the test topic.",
            _ => "MQTT 3 brokers do not report a refused message. Check whether the access rules allow this user to publish and to read the test topic.",
        };
    }

    /// <summary>Finds the HTTP status code in the message of a failed WebSocket upgrade, which .NET does not supply in another way.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The first number with three digits, or null.</returns>
    private static string? FindStatus(string message)
    {
        var start = message.AsSpan().IndexOfAnyInRange('0', '9');
        return start >= 0 && message.Length - start >= StatusLength ? message.Substring(start, StatusLength) : null;
    }
}
