// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO.Pipelines;
using System.Net;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using MQTTnet.AspNetCore;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.AspNetCore.Reactive;
using MQTTnet.Rx.Server.Reactive;
using RxVoid = System.Reactive.Unit;
#else
using MQTTnet.Rx.AspNetCore;
using MQTTnet.Rx.Server;
using RxVoid = ReactiveUI.Primitives.RxVoid;
#endif
using MQTTnet.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies MQTT endpoints in a running ASP.NET Core application.</summary>
[NotInParallel(nameof(AspNetCoreEndpointTests))]
public sealed class AspNetCoreEndpointTests
{
    /// <summary>The path of the MQTT endpoint.</summary>
    private const string Path = "/mqtt";

    /// <summary>The MQTT WebSocket subprotocol.</summary>
    private const string SubProtocol = "mqtt";

    /// <summary>The initial MQTT packet writer buffer size.</summary>
    private const int InitialBufferSize = 4_096;

    /// <summary>The maximum MQTT packet writer buffer size.</summary>
    private const int MaximumBufferSize = 65_535;

    /// <summary>Verifies that connection options apply and that conventions protect the endpoint.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task MapMqttEndpoint_AppliesOptionsAndConventionsAsync()
    {
        var protocols = new List<string>();
        await using var host = await MqttWebHost.StartAsync(
            static services =>
            {
                _ = services.AddAuthentication().AddBearerToken();
                _ = services.AddAuthorization();
                _ = services.WithMqttServer(static options => options.WithoutDefaultEndpoint()).WithMqttConnections();
            },
            application =>
            {
                _ = application.MapMqttEndpoint(Path, options =>
                    protocols.Add(options.WebSockets.SubProtocolSelector!([SubProtocol]) ?? string.Empty));
                _ = application.MapMqttEndpoint("/protected", static options => options.CloseOnAuthenticationExpiration = true)
                    .RequireAuthorization();
            });

        using var client = await host.ConnectWebSocketAsync(Path);
        using var anonymous = CreateWebSocket();

        await Assert.That(client.IsConnected).IsTrue();
        await Assert.That(protocols).IsEquivalentTo([SubProtocol]);
        await Assert.That(async () => await anonymous.ConnectAsync(host.GetUri("ws", "/protected"), CancellationToken.None))
            .Throws<WebSocketException>();
        await Assert.That(anonymous.HttpStatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    /// <summary>Verifies that the WebSocket adapter endpoint serves MQTT and rejects other requests.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task MapMqttWebSocket_ServesOnlyWebSocketsAsync()
    {
        await using var host = await MqttWebHost.StartAsync(
            static services =>
            {
                AddWebSocketServer(services);
                _ = services.AddHttpClient(SubProtocol)
                    .ConfigurePrimaryHttpMessageHandler(static () => new SocketsHttpHandler { UseProxy = false });
            },
            static application => application.UseWebSockets().UseRouting().UseEndpoints(static endpoints =>
                endpoints.MapMqttWebSocket(Path)));

        using var client = await host.ConnectWebSocketAsync(Path);
        using var webSocket = CreateWebSocket();
        await webSocket.ConnectAsync(host.GetUri("ws", Path), CancellationToken.None);
        using var http = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient(SubProtocol);
        using var response = await http.GetAsync(host.GetUri("http", Path));

        await Assert.That(client.IsConnected).IsTrue();
        await Assert.That(webSocket.SubProtocol).IsEqualTo(SubProtocol);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    /// <summary>Verifies that connected WebSocket clients do not delay the shutdown of the application.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task MapMqttWebSocket_DoesNotDelayShutdownAsync()
    {
        await using var host = await MqttWebHost.StartAsync(
            static services =>
            {
                AddWebSocketServer(services);
                _ = services.Configure<HostOptions>(static options => options.ShutdownTimeout = Timeout.InfiniteTimeSpan);
            },
            static application => application.UseWebSockets().UseRouting().UseEndpoints(static endpoints =>
                endpoints.MapMqttWebSocket(Path)));
        using var client = await host.ConnectWebSocketAsync(Path);
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.DisconnectedAsync += eventArgs =>
        {
            _ = disconnected.TrySetResult();
            return Task.CompletedTask;
        };

        await host.StopAsync().WaitAsync(ServerTestSupport.Timeout);

        await disconnected.Task.WaitAsync(ServerTestSupport.Timeout);
        await Assert.That(client.IsConnected).IsFalse();
    }

    /// <summary>Verifies that the reactive adapter forms end with the connection and abort it when they are disposed.</summary>
    /// <param name="isAsynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RunConnection_FollowsSubscriptionAsync(bool isAsynchronous)
    {
        var ended = new SignalRecorder<RxVoid>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = await MqttWebHost.StartAsync(
            AddWebSocketServer,
            application => application.UseWebSockets().Run(async context =>
            {
                using var webSocket = await context.WebSockets.AcceptWebSocketAsync(SubProtocol);
                var adapter = context.RequestServices.GetRequiredService<MqttWebSocketServerAdapter>();
                await using var subscription = isAsynchronous
                    ? await adapter.ObserveRunConnection(webSocket, context).SubscribeAsync(ended, CancellationToken.None)
                    : null;
                using var synchronous = isAsynchronous ? null : adapter.RunConnection(webSocket, context).Subscribe(ended);
                await release.Task;
            }));
        using var first = await host.ConnectWebSocketAsync(Path);
        using var second = await host.ConnectWebSocketAsync(Path);
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        second.DisconnectedAsync += eventArgs =>
        {
            _ = disconnected.TrySetResult();
            return Task.CompletedTask;
        };

        await first.DisconnectAsync(new(), CancellationToken.None);
        _ = await ended.NextAsync();
        await Assert.That(second.IsConnected).IsTrue();
        release.SetResult();
        await disconnected.Task.WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(second.IsConnected).IsFalse();
    }

    /// <summary>Verifies that an attached resource sees the start and is disposed after the stop.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task AttachToMqttServer_DisposesResourceAfterStopAsync()
    {
        var states = new SignalRecorder<bool>();
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = await MqttWebHost.StartAsync(
            AddWebSocketServer,
            application => application.AttachToMqttServer(server => new CallbackDisposable(
                server.IsStartedChanges().Subscribe(states),
                disposed.SetResult)));

        await Assert.That(await states.NextAsync()).IsFalse();
        await Assert.That(await states.NextAsync()).IsTrue();
        await Assert.That(disposed.Task.IsCompleted).IsFalse();
        await host.StopAsync();

        await disposed.Task.WaitAsync(ServerTestSupport.Timeout);
        await Assert.That(await states.NextAsync()).IsFalse();
    }

    /// <summary>Verifies that packets are received until the peer closes the connection.</summary>
    /// <param name="isAsynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ReceivePackets_EndWithConnectionAsync(bool isAsynchronous)
    {
        var formatter = new MqttPacketFormatterAdapter(
            MqttProtocolVersion.V500,
            new MqttBufferWriter(InitialBufferSize, MaximumBufferSize));
        var pipes = DuplexPipe.CreateConnectionPair(PipeOptions.Default, PipeOptions.Default);
        using var connection = new MqttConnectionContext(formatter, new DefaultConnectionContext { Transport = pipes.Transport });
        var received = new SignalRecorder<MqttPacket>();
        await using var subscription = isAsynchronous
            ? await connection.ObserveReceivePackets().SubscribeAsync(received, CancellationToken.None)
            : null;
        using var synchronous = isAsynchronous ? null : connection.ReceivePackets().Subscribe(received);
        byte[] pingRequest = [0xC0, 0x00];

        _ = await pipes.Application.Output.WriteAsync(pingRequest);
        _ = await pipes.Application.Output.WriteAsync(pingRequest);
        await Assert.That(await received.NextAsync()).IsTypeOf<MqttPingReqPacket>();
        await Assert.That(await received.NextAsync()).IsTypeOf<MqttPingReqPacket>();
        await pipes.Application.Output.CompleteAsync();

        await Assert.That(await received.EndAsync()).IsTypeOf<MqttCommunicationException>();
    }

    /// <summary>Adds a broker that receives its connections from the WebSocket adapter.</summary>
    /// <param name="services">The services.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddWebSocketServer(IServiceCollection services) => services
        .WithHostedMqttServer(static options => options.WithoutDefaultEndpoint())
        .WithMqttWebSocketServerAdapter();

    /// <summary>Creates a WebSocket that asks for MQTT and records the HTTP status.</summary>
    /// <returns>The WebSocket.</returns>
    private static ClientWebSocket CreateWebSocket()
    {
        var webSocket = new ClientWebSocket();
        webSocket.Options.AddSubProtocol(SubProtocol);
        webSocket.Options.CollectHttpResponseDetails = true;
        webSocket.Options.Proxy = null;
        return webSocket;
    }

    /// <summary>Disposes a resource and reports it.</summary>
    /// <param name="resource">The resource.</param>
    /// <param name="onDisposed">Runs after the resource was disposed.</param>
    private sealed class CallbackDisposable(IDisposable resource, Action onDisposed) : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose()
        {
            resource.Dispose();
            onDisposed();
        }
    }
}
