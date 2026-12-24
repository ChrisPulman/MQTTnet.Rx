// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Rx.Toolkit.Diagnostics;

namespace MQTTnet.Rx.Toolkit.Tests.Diagnostics;

/// <summary>Verifies which endpoint the connection test checks.</summary>
public sealed class DiagnosticTargetTests
{
    /// <summary>The broker name.</summary>
    private const string Host = "broker.example";

    /// <summary>The normal port of MQTT over TLS.</summary>
    private const int SecurePort = 8883;

    /// <summary>Checks a TCP connection with and without TLS.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TcpEndpointIsReadAsync()
    {
        const int port = 1883;
        var plain = DiagnosticTarget.From(new MqttClientOptionsBuilder().WithTcpServer(Host, port).Build());
        await Assert.That(plain).IsEqualTo(new(Host, port, AddressFamily.Unspecified) { TlsHost = Host });
        var secure = DiagnosticTarget.From(new MqttClientOptionsBuilder()
            .WithTcpServer(Host, SecurePort, AddressFamily.InterNetwork)
            .WithTlsOptions(static tls => tls.UseTls().WithTargetHost("tls.example"))
            .Build());
        await Assert.That(secure.Tls).IsNotNull();
        await Assert.That(secure.TlsHost).IsEqualTo("tls.example");
        await Assert.That(secure.AddressFamily).IsEqualTo(AddressFamily.InterNetwork);
        var address = DiagnosticTarget.From(new MqttClientOptionsBuilder().WithEndPoint(new IPEndPoint(IPAddress.Loopback, port)).Build());
        await Assert.That(address.Host).IsEqualTo("127.0.0.1");
        await Assert.That(address.TlsHost).IsEmpty();
    }

    /// <summary>Checks that a dual-mode socket also uses IPv4 addresses.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DualModeUsesBothFamiliesAsync()
    {
        var options = new MqttClientTcpOptions { RemoteEndpoint = new DnsEndPoint(Host, SecurePort), AddressFamily = AddressFamily.InterNetworkV6, DualMode = true };
        await Assert.That(DiagnosticTarget.From(new() { ChannelOptions = options }).AddressFamily).IsEqualTo(AddressFamily.Unspecified);
        options.DualMode = false;
        await Assert.That(DiagnosticTarget.From(new() { ChannelOptions = options }).AddressFamily).IsEqualTo(AddressFamily.InterNetworkV6);
    }

    /// <summary>Checks that a WebSocket address is completed and shown without credentials and tokens.</summary>
    /// <param name="uri">The configured address.</param>
    /// <param name="useTls">Whether TLS is configured.</param>
    /// <param name="address">The displayed address.</param>
    /// <param name="port">The port.</param>
    /// <param name="isSecure">Whether the connection is encrypted.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("ws://127.0.0.1:8083/mqtt?token=secret", false, "ws://127.0.0.1:8083/mqtt", 8083, false)]
    [Arguments("WSS://user:secret@127.0.0.1/mqtt", false, "wss://127.0.0.1/mqtt", 443, true)]
    [Arguments("127.0.0.1:9001/ws", false, "ws://127.0.0.1:9001/ws", 9001, false)]
    [Arguments("127.0.0.1/ws", true, "wss://127.0.0.1/ws", 443, true)]
    public async Task WebSocketAddressIsReadAsync(string uri, bool useTls, string address, int port, bool isSecure)
    {
        var options = new MqttClientWebSocketOptions { Uri = uri, ProxyOptions = new() { Address = "http://proxy.example:3128", BypassList = [".*"] } };
        if (useTls)
        {
            options.TlsOptions = new() { UseTls = true };
        }

        var target = DiagnosticTarget.From(new() { ChannelOptions = options });
        await Assert.That(target.Address).IsEqualTo(address);
        await Assert.That(target.Port).IsEqualTo(port);
        await Assert.That(target.IsProxied).IsFalse();
        await Assert.That(target.Tls is not null).IsEqualTo(isSecure);
        await Assert.That(target.TlsHost).IsEqualTo("127.0.0.1");
    }

    /// <summary>Checks that the first connection goes to a configured proxy.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ProxyIsFirstEndpointAsync()
    {
        const int proxyPort = 3128;
        var options = new MqttClientWebSocketOptions { Uri = $"wss://{Host}/mqtt", ProxyOptions = new() { Address = "http://proxy.example:3128" } };
        var target = DiagnosticTarget.From(new() { ChannelOptions = options });
        await Assert.That(target.Host).IsEqualTo("proxy.example");
        await Assert.That(target.Port).IsEqualTo(proxyPort);
        await Assert.That(target.IsProxied).IsTrue();
        await Assert.That(target.TlsHost).IsEqualTo(Host);
    }
}
