// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using MQTTnet.Adapter;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using MQTTnet.Server;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the status of clients that use unusual transports.</summary>
public sealed class ServerClientStatusTests
{
    /// <summary>The identifier of the client without a network endpoint.</summary>
    private const string ClientId = "in-process";

    /// <summary>The initial size of the packet buffer.</summary>
    private const int BufferSize = 4_096;

    /// <summary>Verifies that a client of an in-process transport has a snapshot without an endpoint.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Properties_AcceptClientWithoutEndpointAsync()
    {
        var channel = Substitute.For<IMqttChannelAdapter>();
        _ = channel.RemoteEndPoint.Returns((EndPoint?)null);
        _ = channel.PacketFormatterAdapter.Returns(new MqttPacketFormatterAdapter(
            MqttProtocolVersion.V500,
            new MqttBufferWriter(BufferSize, BufferSize)));
        _ = channel.SendPacketAsync(Arg.Any<MqttPacket>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _ = channel.ReceivePacketAsync(Arg.Any<CancellationToken>()).Returns(
            static _ => Task.FromResult<MqttPacket>(new MqttConnectPacket { ClientId = ClientId }),
            static call => WaitForCancellationAsync(call.Arg<CancellationToken>()));
        var options = new MqttServerOptionsBuilder().WithoutDefaultEndpoint().Build();
        using var server = new MqttServerFactory().CreateMqttServer(options, [new InProcessServerAdapter(channel)]);
        var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.ClientConnectedAsync += _ =>
        {
            connected.SetResult();
            return Task.CompletedTask;
        };
        await server.StartAsync();
        await connected.Task.WaitAsync(ServerTestSupport.Timeout);

        var client = (await server.GetClientsAsync())[0];
        var properties = client.Properties();
        await server.StopAsync(new());

        await Assert.That(properties.Id).IsEqualTo(ClientId);
        await Assert.That(properties.RemoteEndPoint).IsNull();
        await Assert.That(properties.Endpoint).IsNull();
    }

    /// <summary>Waits until the broker closes the connection.</summary>
    /// <param name="cancellationToken">The connection token.</param>
    /// <returns>A task that ends with the connection.</returns>
    private static async Task<MqttPacket> WaitForCancellationAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken);
        return new MqttDisconnectPacket();
    }
}
