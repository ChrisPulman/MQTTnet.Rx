// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using MQTTnet.Formatter;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>A broker on a free IPv4 loopback port that the tested session does not own.</summary>
internal sealed class LoopbackBroker : IAsyncDisposable
{
    /// <summary>The client identifier of the created options.</summary>
    internal const string ClientId = "toolkit-test";

    /// <summary>Initializes a new instance of the <see cref="LoopbackBroker"/> class.</summary>
    /// <param name="server">The started server.</param>
    /// <param name="port">The TCP port.</param>
    private LoopbackBroker(MqttServer server, int port)
    {
        Server = server;
        Port = port;
    }

    /// <summary>Gets the TCP port.</summary>
    internal int Port { get; }

    /// <summary>Gets the server.</summary>
    internal MqttServer Server { get; }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Server.IsStarted)
        {
            await Server.StopAsync(new());
        }

        Server.Dispose();
    }

    /// <summary>Creates client options for a loopback port.</summary>
    /// <param name="port">The broker port.</param>
    /// <returns>The options builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static MqttClientOptionsBuilder CreateOptions(int port) => new MqttClientOptionsBuilder()
        .WithTcpServer(IPAddress.Loopback.ToString(), port)
        .WithProtocolVersion(MqttProtocolVersion.V500)
        .WithClientId(ClientId);

    /// <summary>Finds a free loopback port.</summary>
    /// <returns>The port.</returns>
    internal static int FindPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Starts a broker on a free port.</summary>
    /// <param name="prepare">Attaches handlers before the start.</param>
    /// <returns>The running broker.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task<LoopbackBroker> StartAsync(Action<MqttServer> prepare) => StartAsync(FindPort(), prepare);

    /// <summary>Starts a broker.</summary>
    /// <param name="port">The TCP port.</param>
    /// <param name="prepare">Attaches handlers before the start.</param>
    /// <returns>The running broker.</returns>
    internal static async Task<LoopbackBroker> StartAsync(int port, Action<MqttServer> prepare)
    {
        var server = new MqttServerFactory().CreateMqttServer(new MqttServerOptionsBuilder()
            .WithDefaultEndpoint()
            .WithDefaultEndpointPort(port)
            .WithDefaultEndpointBoundIPAddress(IPAddress.Loopback)
            .WithDefaultEndpointBoundIPV6Address(IPAddress.None)
            .WithPersistentSessions()
            .Build());
        prepare(server);
        await server.StartAsync();
        return new(server, port);
    }

    /// <summary>Creates client options for this broker.</summary>
    /// <returns>The options builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal MqttClientOptionsBuilder CreateOptions() => CreateOptions(Port);
}
