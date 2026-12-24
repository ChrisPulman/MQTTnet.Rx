// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using MQTTnet.Server;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ClientCreate = MQTTnet.Rx.Client.Reactive.Create;
#else
using ReactiveUI.Primitives;
using ClientCreate = MQTTnet.Rx.Client.Create;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that clients use the keep alive of the broker.</summary>
public sealed class ServerKeepAliveTests
{
    /// <summary>The keep alive in seconds that the broker demands.</summary>
    private const ushort Demanded = 1;

    /// <summary>The number of ping requests that proves a repeated use of the demanded value.</summary>
    private const int PingCount = 2;

    /// <summary>A keep alive that no test waits for.</summary>
    private static readonly TimeSpan LongPeriod = TimeSpan.FromMinutes(1);

    /// <summary>The ways to connect a client.</summary>
    public enum ClientKind
    {
        /// <summary>The library connects the client.</summary>
        Configured = 0,

        /// <summary>A resilient client connects itself.</summary>
        Resilient = 1,

        /// <summary>The user connects a client of the library.</summary>
        ConnectedByUser = 2,

        /// <summary>The user connects a client that MQTTnet created.</summary>
        CreatedByUser = 3,
    }

    /// <summary>A client pings as often as the broker demands and keeps its connection, also without a keep alive of its own.</summary>
    /// <param name="kind">The way to connect the client.</param>
    /// <param name="hasKeepAlive">Whether the client has a keep alive of its own.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MatrixDataSource]
    public async Task DemandedPeriod_IsUsedAsync(
        [Matrix(ClientKind.Configured, ClientKind.Resilient, ClientKind.ConnectedByUser, ClientKind.CreatedByUser)] ClientKind kind,
        [Matrix(true, false)] bool hasKeepAlive)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        using var advertisement = broker.Server.AdvertiseCapabilities(new() { ServerKeepAlive = Demanded });
        var pings = new SignalRecorder<InterceptingPacketEventArgs>();
        using var pingSubscription = broker.Server.InterceptingInboundPacket().Where(static args => args.Packet is MqttPingReqPacket).Subscribe(pings);
        var disconnections = 0;
        using var disconnectSubscription = broker.Server.ClientDisconnected().Subscribe(_ => Interlocked.Increment(ref disconnections));

        using var connection = await ConnectAsync(kind, CreateOptions(broker.Port, hasKeepAlive ? LongPeriod : TimeSpan.Zero));

        for (var index = 0; index < PingCount; index++)
        {
            _ = await pings.NextAsync();
        }

        await Assert.That(Volatile.Read(ref disconnections)).IsEqualTo(0);
    }

    /// <summary>A new connection requests the configured keep alive again.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ConfiguredPeriod_IsRequestedAgainAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var requested = new SignalRecorder<ValidatingConnectionEventArgs>();
        using var subscription = broker.Server.ValidatingConnection().Subscribe(requested);
        using var client = new MqttClientFactory().CreateMqttClient().UseServerKeepAlive().UseServerKeepAlive();
        var options = CreateOptions(broker.Port, LongPeriod);

        using (broker.Server.AdvertiseCapabilities(new() { ServerKeepAlive = Demanded }))
        {
            _ = await client.ConnectAsync(options);
        }

        await Assert.That(options.KeepAlivePeriod).IsEqualTo(TimeSpan.FromSeconds(Demanded));
        await ServerTestSupport.DisconnectAsync(broker.Server, client);
        _ = await client.ConnectAsync(options);

        await Assert.That(options.KeepAlivePeriod).IsEqualTo(LongPeriod);
        await Assert.That((await requested.NextAsync()).KeepAlivePeriod).IsEqualTo((ushort)LongPeriod.TotalSeconds);
        await Assert.That((await requested.NextAsync()).KeepAlivePeriod).IsEqualTo((ushort)LongPeriod.TotalSeconds);
    }

    /// <summary>A value that the user sets while the client is connected is used for the next connection.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ChangedPeriod_IsNotReplacedAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        using var client = new MqttClientFactory().CreateMqttClient().UseServerKeepAlive();
        var options = CreateOptions(broker.Port, TimeSpan.Zero);
        using (broker.Server.AdvertiseCapabilities(new() { ServerKeepAlive = Demanded }))
        {
            _ = await client.ConnectAsync(options);
        }

        options.KeepAlivePeriod = LongPeriod;
        await ServerTestSupport.DisconnectAsync(broker.Server, client);
        _ = await client.ConnectAsync(options);

        await Assert.That(options.KeepAlivePeriod).IsEqualTo(LongPeriod);
    }

    /// <summary>A client keeps a value that is shorter than the demanded one, and an MQTT 3 client has no demanded one.</summary>
    /// <param name="version">The protocol version.</param>
    /// <param name="demanded">The value of the broker.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(MqttProtocolVersion.V500, ushort.MaxValue)]
    [Arguments(MqttProtocolVersion.V311, Demanded)]
    public async Task OwnPeriod_IsKeptAsync(MqttProtocolVersion version, ushort demanded)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        using var advertisement = broker.Server.AdvertiseCapabilities(new() { ServerKeepAlive = demanded });
        using var client = new MqttClientFactory().CreateMqttClient().UseServerKeepAlive();
        var options = CreateOptions(broker.Port, LongPeriod);
        options.ProtocolVersion = version;

        _ = await client.ConnectAsync(options);

        await Assert.That(options.KeepAlivePeriod).IsEqualTo(LongPeriod);
    }

    /// <summary>The options are changed only by the answer to a connection request, also after an attempt without an answer.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task OnlyTheAnswer_ChangesTheOptionsAsync()
    {
        const byte pingResponse = 0xD0;
        byte[] answer = [0x20, 0x06, 0x00, 0x00, 0x03, 0x13, 0x00, 0x01];
        var options = CreateOptions(0, LongPeriod);
        using var client = new ScriptedMqttClient();
        _ = await client.UseServerKeepAlive().ConnectAsync(options);

        await client.RaiseConnectingAsync(options);
        await client.RaiseConnectingAsync(options);
        await Assert.That(client.GetPacketHandlerCount()).IsEqualTo(1);
        await client.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Outbound, answer));
        await client.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Inbound, [pingResponse, 0]));
        await Assert.That(options.KeepAlivePeriod).IsEqualTo(LongPeriod);
        await client.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Inbound, answer));

        await Assert.That(options.KeepAlivePeriod).IsEqualTo(TimeSpan.FromSeconds(Demanded));
        await Assert.That(client.GetPacketHandlerCount()).IsEqualTo(0);
    }

    /// <summary>A missing client is refused.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task MissingClient_IsRefusedAsync() =>
        await Assert.That(static () => ((IMqttClient)null!).UseServerKeepAlive()).Throws<ArgumentNullException>();

    /// <summary>Creates client options.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="keepAlive">The keep alive, or zero for none.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptions CreateOptions(int port, TimeSpan keepAlive) =>
        new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", port).WithKeepAlivePeriod(keepAlive).Build();

    /// <summary>Connects a client.</summary>
    /// <param name="kind">The way to connect it.</param>
    /// <param name="options">The client options.</param>
    /// <returns>A resource that keeps the client connected.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is unknown.</exception>
    private static async Task<IDisposable> ConnectAsync(ClientKind kind, MqttClientOptions options)
    {
        var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        switch (kind)
        {
            case ClientKind.Configured:
                {
                    var configured = ClientCreate.MqttClient().WithClientOptions(options).Subscribe(_ => connected.TrySetResult());
                    await connected.Task.WaitAsync(ServerTestSupport.Timeout);
                    return configured;
                }

            case ClientKind.Resilient:
                {
                    var resilient = ClientCreate.ResilientMqttClient().WithResilientClientOptions(builder => builder.WithClientOptions(options)).WhenReady()
                        .Subscribe(_ => connected.TrySetResult());
                    await connected.Task.WaitAsync(ServerTestSupport.Timeout);
                    return resilient;
                }

            case ClientKind.ConnectedByUser:
                {
                    var client = new TaskCompletionSource<IMqttClient>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var subscription = ClientCreate.MqttClient().Subscribe(client.SetResult);
                    _ = await (await client.Task).ConnectAsync(options);
                    return subscription;
                }

            case ClientKind.CreatedByUser:
                {
                    var client = new MqttClientFactory().CreateMqttClient().UseServerKeepAlive();
                    _ = await client.ConnectAsync(options);
                    return client;
                }

            default:
                {
                    throw new ArgumentOutOfRangeException(nameof(kind));
                }
        }
    }
}
