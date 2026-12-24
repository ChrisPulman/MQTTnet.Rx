// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies what a broker tells its clients in the connection acknowledgement.</summary>
public sealed class ServerCapabilityTests
{
    /// <summary>The advertised limits.</summary>
    private static readonly MqttAdvertisedCapabilities Capabilities = new()
    {
        ServerKeepAlive = 7,
        ReceiveMaximum = 5,
        MaximumPacketSize = 4_096,
        MaximumQualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce,
        TopicAliasMaximum = 3,
        RetainAvailable = false,
        ResponseInformation = "responses/",
    };

    /// <summary>Verifies that MQTT 5 clients receive the limits until the resource is disposed.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task AdvertiseCapabilities_ReachesClientsUntilDisposedAsync()
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        await server.StartAsync();

        var before = await ConnectAsync(port, MqttProtocolVersion.V500);
        MqttClientConnectResult limited;
        using (server.AdvertiseCapabilities(Capabilities))
        {
            limited = await ConnectAsync(port, MqttProtocolVersion.V500);
            var legacy = await ConnectAsync(port, MqttProtocolVersion.V311);
            await Assert.That(legacy.ResultCode).IsEqualTo(MqttClientConnectResultCode.Success);
        }

        var after = await ConnectAsync(port, MqttProtocolVersion.V500);

        await Assert.That(limited.ServerKeepAlive).IsEqualTo(Capabilities.ServerKeepAlive!.Value);
        await Assert.That(limited.ReceiveMaximum).IsEqualTo(Capabilities.ReceiveMaximum);
        await Assert.That(limited.MaximumPacketSize).IsEqualTo(Capabilities.MaximumPacketSize);
        await Assert.That(limited.MaximumQoS).IsEqualTo(Capabilities.MaximumQualityOfServiceLevel!.Value);
        await Assert.That(limited.TopicAliasMaximum).IsEqualTo(Capabilities.TopicAliasMaximum!.Value);
        await Assert.That(limited.RetainAvailable).IsFalse();
        await Assert.That(limited.ResponseInformation).IsEqualTo(Capabilities.ResponseInformation);
        await Assert.That(after.MaximumPacketSize).IsEqualTo(before.MaximumPacketSize);
        await Assert.That(after.MaximumQoS).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
    }

    /// <summary>Verifies that limits without a value keep what the broker sends.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EmptyCapabilities_KeepBrokerValuesAsync()
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        await server.StartAsync();
        var expected = await ConnectAsync(port, MqttProtocolVersion.V500);

        using var advertisement = server.AdvertiseCapabilities(new());
        var actual = await ConnectAsync(port, MqttProtocolVersion.V500);

        await Assert.That(actual.ServerKeepAlive).IsEqualTo(expected.ServerKeepAlive);
        await Assert.That(actual.ReceiveMaximum).IsEqualTo(expected.ReceiveMaximum);
        await Assert.That(actual.TopicAliasMaximum).IsEqualTo(expected.TopicAliasMaximum);
        await Assert.That(actual.RetainAvailable).IsEqualTo(expected.RetainAvailable);
        await Assert.That(actual.ResponseInformation).IsEqualTo(expected.ResponseInformation);
    }

    /// <summary>Verifies that only connection acknowledgements are observed.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ConnAckPackets_ContainOnlyAcknowledgementsAsync()
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        await server.StartAsync();
        var synchronous = new SignalRecorder<InterceptingPacketEventArgs>();
        var asynchronous = new SignalRecorder<InterceptingPacketEventArgs>();
        using var first = server.ConnAckPackets().Subscribe(synchronous);
        await using var second = await server.ObserveConnAckPackets().SubscribeAsync(asynchronous, CancellationToken.None);

        foreach (var clientId in new[] { "first", "second" })
        {
            using var client = await ServerTestSupport.ConnectAsync(port, clientId);
            _ = await client.SubscribeAsync("any/topic");
            await Assert.That((await synchronous.NextAsync()).Packet).IsTypeOf<MqttConnAckPacket>();
            await Assert.That((await asynchronous.NextAsync()).Packet).IsTypeOf<MqttConnAckPacket>();
        }
    }

    /// <summary>Connects a client for a moment and reads the connection result.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="version">The protocol version.</param>
    /// <returns>The connection result.</returns>
    private static async Task<MqttClientConnectResult> ConnectAsync(int port, MqttProtocolVersion version)
    {
        using var client = new MqttClientFactory().CreateMqttClient();
        using var cancellation = new CancellationTokenSource(ServerTestSupport.Timeout);
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(IPAddress.Loopback.ToString(), port)
            .WithProtocolVersion(version)
            .Build();
        return await client.ConnectAsync(options, cancellation.Token);
    }
}
