// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using MQTTnet.Server;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies how endpoints adapt to hosts with and without IPv6.</summary>
public sealed class ServerEndpointAdaptationTests
{
    /// <summary>The configured port.</summary>
    private const int Port = 21_883;

    /// <summary>Verifies that the default IPv6 listeners are turned off only when the host has no IPv6.</summary>
    /// <param name="isIPv6Supported">Whether the host supports IPv6.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task AdaptToHost_ChangesDefaultListenersWithoutIPv6Async(bool isIPv6Supported)
    {
        var options = new MqttServerOptionsBuilder().WithDefaultEndpoint().WithEncryptedEndpoint().Build();
        var expected = isIPv6Supported ? IPAddress.IPv6Any : IPAddress.None;

        var adapted = options.AdaptToHost(isIPv6Supported);

        await Assert.That(adapted).IsSameReferenceAs(options);
        await Assert.That(options.DefaultEndpointOptions.BoundInterNetworkV6Address).IsEqualTo(expected);
        await Assert.That(options.TlsEndpointOptions.BoundInterNetworkV6Address).IsEqualTo(expected);
        await Assert.That(options.DefaultEndpointOptions.BoundInterNetworkAddress).IsEqualTo(IPAddress.Any);
    }

    /// <summary>Verifies that an explicitly chosen IPv6 address is kept.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task AdaptToHost_KeepsExplicitAddressAsync()
    {
        var options = new MqttServerOptionsBuilder()
            .WithDefaultEndpointBoundIPV6Address(IPAddress.IPv6Loopback)
            .Build()
            .AdaptToHost(false);

        await Assert.That(options.DefaultEndpointOptions.BoundInterNetworkV6Address).IsEqualTo(IPAddress.IPv6Loopback);
        await Assert.That(options.TlsEndpointOptions.BoundInterNetworkV6Address).IsEqualTo(IPAddress.None);
    }

    /// <summary>Verifies that the adaptation requires options.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task AdaptToHost_RejectsMissingOptionsAsync()
    {
        MqttServerOptions? options = null;

        await Assert.That(() => options!.AdaptToHost(false)).Throws<ArgumentNullException>();
    }

    /// <summary>Verifies the loopback addresses for both levels of IPv6 support.</summary>
    /// <param name="isIPv6Supported">Whether the host supports IPv6.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task WithLoopbackEndpoint_BindsLoopbackAddressesAsync(bool isIPv6Supported)
    {
        var endpoint = new MqttServerOptionsBuilder().WithLoopbackEndpoint(Port, isIPv6Supported).Build().DefaultEndpointOptions;

        await Assert.That(endpoint.IsEnabled).IsTrue();
        await Assert.That(endpoint.Port).IsEqualTo(Port);
        await Assert.That(endpoint.BoundInterNetworkAddress).IsEqualTo(IPAddress.Loopback);
        await Assert.That(endpoint.BoundInterNetworkV6Address)
            .IsEqualTo(isIPv6Supported ? IPAddress.IPv6Loopback : IPAddress.None);
    }

    /// <summary>Verifies that the probe distinguishes addresses of this machine from other addresses.</summary>
    /// <param name="address">The probed address. The second one is reserved for documentation.</param>
    /// <param name="isExpected">Whether a listener can use the address.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments("127.0.0.1", true)]
    [Arguments("192.0.2.1", false)]
    public async Task ListenerProbe_ReportsUsableAddressesAsync(string address, bool isExpected) =>
        await Assert.That(ListenerProbe.CanBind(IPAddress.Parse(address))).IsEqualTo(isExpected);

    /// <summary>Verifies that the loopback endpoint opens with the network stack of this machine.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task WithLoopbackEndpoint_StartsOnThisMachineAsync()
    {
        var options = new MqttServerOptionsBuilder().WithLoopbackEndpoint(0).Build();
        using var server = new MqttServerFactory().CreateMqttServer(options);

        await server.StartAsync();

        await Assert.That(options.DefaultEndpointOptions.BoundInterNetworkV6Address)
            .IsEqualTo(ListenerProbe.CanBind(IPAddress.IPv6Loopback) ? IPAddress.IPv6Loopback : IPAddress.None);
        await server.StopAsync(new());
    }
}
