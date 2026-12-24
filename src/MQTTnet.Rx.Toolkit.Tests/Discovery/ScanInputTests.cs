// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using MQTTnet.Rx.Toolkit.Discovery;

namespace MQTTnet.Rx.Toolkit.Tests.Discovery;

/// <summary>Verifies the hosts, subnets and ports of a scan.</summary>
public sealed class ScanInputTests
{
    /// <summary>The prefix of a subnet with 256 addresses.</summary>
    private const int NormalPrefix = 24;

    /// <summary>The announced name.</summary>
    private const string Name = "Line 1";

    /// <summary>Checks that hosts and subnets are listed once.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task HostsAreListedOnceAsync()
    {
        const int normalCount = 254;
        await Assert.That(HostList.Parse(" broker.example;BROKER.example,192.168.1.6\n192.168.1.5/30 fe80::1")).IsEquivalentTo(["broker.example", "192.168.1.6", "192.168.1.5", "fe80::1"]);
        await Assert.That(HostList.Parse("10.1.2.3/32")).IsEquivalentTo(["10.1.2.3"]);
        await Assert.That(HostList.Parse("172.16.0.0/31")).IsEquivalentTo(["172.16.0.0", "172.16.0.1"]);
        var all = HostList.Parse("192.168.1.77/24");
        await Assert.That(all).Count().IsEqualTo(normalCount);
        await Assert.That(all[0]).IsEqualTo("192.168.1.1");
        await Assert.That(all[^1]).IsEqualTo("192.168.1.254");
    }

    /// <summary>Checks that public, large and invalid ranges are refused.</summary>
    /// <param name="text">The input.</param>
    /// <param name="expected">A part of the explanation.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("", "Enter 1 to 1024 hosts")]
    [Arguments("10.0.0.0/24 10.0.1.0/24 10.0.2.0/24 10.0.3.0/24 10.0.4.0/24", "Enter 1 to 1024 hosts")]
    [Arguments("8.8.8.0/24", "public subnet")]
    [Arguments("172.32.0.0/24", "public subnet")]
    [Arguments("192.168.0.0/16", "at most 256 addresses")]
    [Arguments("192.168.0.0/33", "at most 256 addresses")]
    [Arguments("192.168.0.0/x", "at most 256 addresses")]
    [Arguments("broker.example/24", "at most 256 addresses")]
    [Arguments("fe80::/64", "at most 256 addresses")]
    [Arguments("broker:1883", "Enter ports in the other field")]
    public async Task UnsafeRangeIsRefusedAsync(string text, string expected) =>
        await Assert.That(() => HostList.Parse(text)).Throws<FormatException>().WithMessageContaining(expected);

    /// <summary>Checks the ports and their transports.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PortsAreReadAsync()
    {
        const int plain = 1883;
        const int secure = 8883;
        const int webSocket = 8083;
        const int secureWebSocket = 8084;
        await Assert.That(ProbePort.Parse("1883, 1883/tcp 8883/TLS;8083/ws 8084/wss")).IsEquivalentTo(
        [
            new ProbePort(plain, ProbeTransport.Tcp),
            new(secure, ProbeTransport.Tls),
            new(webSocket, ProbeTransport.WebSocket),
            new(secureWebSocket, ProbeTransport.SecureWebSocket),
        ]);
        await Assert.That(ProbePort.Parse(ProbePort.UsualPorts)).IsNotEmpty();
    }

    /// <summary>Checks that invalid ports are refused.</summary>
    /// <param name="text">The input.</param>
    /// <param name="expected">A part of the explanation.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("", "Enter 1 to 16 ports")]
    [Arguments("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17", "Enter 1 to 16 ports")]
    [Arguments("0", "'0' is not a port")]
    [Arguments("65536", "'65536' is not a port")]
    [Arguments("mqtt", "'mqtt' is not a port")]
    [Arguments("1883/udp", "'1883/udp' is not a port")]
    public async Task InvalidPortIsRefusedAsync(string text, string expected) =>
        await Assert.That(() => ProbePort.Parse(text)).Throws<FormatException>().WithMessageContaining(expected);

    /// <summary>Checks which addresses of this computer are used.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OnlyPrivateSubnetsAreOfferedAsync()
    {
        const int largePrefix = 16;
        const int smallPrefix = 28;
        const int addressBits = 32;
        List<LocalAddress> addresses =
        [
            new(IPAddress.Loopback, NormalPrefix),
            new(IPAddress.IPv6Loopback, NormalPrefix),
            new(IPAddress.Parse("172.17.3.4"), largePrefix),
            new(IPAddress.Parse("172.17.3.5"), NormalPrefix),
            new(IPAddress.Parse("10.0.0.200"), smallPrefix),
            new(IPAddress.Parse("10.8.0.6"), addressBits),
            new(IPAddress.Parse("203.0.113.5"), NormalPrefix),
        ];
        await Assert.That(LocalAddress.GetSubnets(addresses)).IsEquivalentTo(["172.17.3.0/24", "10.0.0.192/28", "10.8.0.6/32"]);
        await Assert.That(LocalAddress.GetNetworkAddresses(addresses)).Count().IsEqualTo(addresses.Count - 1 - 1);
        await Assert.That(LocalAddress.FindAll().ConvertAll(static item => item.Address)).Contains(IPAddress.Loopback);
    }

    /// <summary>Checks that the results of two searches are combined.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SearchesAreCombinedAsync()
    {
        const int port = 8083;
        var announced = new DiscoveredBroker("gateway", port, ProbeTransport.WebSocket, Name, "mDNS", "version=2");
        var scanned = new DiscoveredBroker("GATEWAY", port, ProbeTransport.WebSocket, string.Empty, "Port scan", "MQTT 5.");
        await Assert.That(announced.IsSameEndpoint(scanned)).IsTrue();
        await Assert.That(announced.IsSameEndpoint(scanned with { Port = 1 })).IsFalse();
        await Assert.That(announced.IsSameEndpoint(scanned with { Transport = ProbeTransport.SecureWebSocket })).IsFalse();
        await Assert.That(scanned.Merge(announced)).IsEqualTo(scanned with { Name = Name, Source = "mDNS, Port scan", Detail = "MQTT 5. version=2" });
        await Assert.That(announced.Merge(scanned).Name).IsEqualTo(Name);
        await Assert.That(announced.Merge(announced)).IsSameReferenceAs(announced);
        await Assert.That(announced.WebSocketUri).IsEqualTo(string.Create(CultureInfo.InvariantCulture, $"ws://gateway:{port}/mqtt"));
        await Assert.That((announced with { Host = "fe80::1", Transport = ProbeTransport.SecureWebSocket }).WebSocketUri).IsEqualTo("wss://[fe80::1]:8083/mqtt");
    }
}
