// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
using ServerCreate = MQTTnet.Rx.Server.Reactive.Create;
#else
using MQTTnet.Rx.Server;
using ServerCreate = MQTTnet.Rx.Server.Create;
#endif
using MQTTnet.Server;
using MQTTnet.Server.Internal.Adapter;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the start and stop configuration of a server factory.</summary>
[NotInParallel(nameof(ServerLifetimeOptionsTests))]
public sealed class ServerLifetimeOptionsTests
{
    /// <summary>The number of attempts a factory makes to start a broker.</summary>
    private const int StartAttempts = 3;

    /// <summary>Verifies that the callback observes the broker from its start until its stop.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ConfigureBeforeStart_ObservesCompleteLifetimeAsync()
    {
        var events = new List<string>();
        var options = new MqttServerLifetimeOptions
        {
            ConfigureBeforeStart = server =>
            {
                events.Add($"prepared:{server.IsStarted}");
                var started = server.Started().Subscribe(_ => events.Add("started"));
                var stopped = server.Stopped().Subscribe(_ => events.Add("stopped"));
                return new Release(() =>
                {
                    started.Dispose();
                    stopped.Dispose();
                    events.Add("released");
                });
            },
        };

        var (_, subscription) = await ServerTestSupport.StartAsync(ServerCreate.MqttServer(BuildWithoutEndpoint, options));
        subscription.Dispose();

        await Assert.That(events).IsEquivalentTo(["prepared:False", "started", "stopped", "released"]);
    }

    /// <summary>Verifies that the callback resource is released for every broker that cannot start.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ConfigureBeforeStart_ReleasesResourceAfterFailedStartAsync()
    {
        using var occupied = new TcpListener(IPAddress.Loopback, 0);
        occupied.Start();
        var port = ((IPEndPoint)occupied.LocalEndpoint).Port;
        var released = 0;
        var options = new MqttServerLifetimeOptions { ConfigureBeforeStart = _ => new Release(() => released++) };

        await Assert.That(async () => await ServerTestSupport.StartAsync(
                ServerCreate.MqttServer(builder => builder.WithLoopbackEndpoint(port).Build(), options)))
            .Throws<Exception>();

        await Assert.That(released).IsEqualTo(StartAttempts);
    }

    /// <summary>Verifies that the stop options tell connected clients why the broker stops.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task StopOptions_ReachConnectedClientsAsync()
    {
        var port = ServerTestSupport.ReservePort();
        var options = new MqttServerLifetimeOptions
        {
            Logger = new MqttNetNullLogger(),
            Adapters = [new MqttTcpServerAdapter()],
            StopOptions = new MqttServerStopOptionsBuilder()
                .WithDefaultClientDisconnectOptions(static builder => builder
                    .WithReasonCode(MqttDisconnectReasonCode.ServerShuttingDown)
                    .WithReasonString("maintenance"))
                .Build(),
        };
        var (_, subscription) = await ServerTestSupport.StartAsync(
            ServerCreate.MqttServerSignal(builder => builder.WithLoopbackEndpoint(port).Build(), options));
        using var client = await ServerTestSupport.ConnectAsync(
            port,
            "stop-options",
            static builder => builder.WithProtocolVersion(MqttProtocolVersion.V500));
        var disconnected = new TaskCompletionSource<MqttClientDisconnectedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.DisconnectedAsync += eventArgs =>
        {
            _ = disconnected.TrySetResult(eventArgs);
            return Task.CompletedTask;
        };

        await subscription.DisposeAsync();
        var result = await disconnected.Task.WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(result.Reason).IsEqualTo(MqttClientDisconnectReason.ServerShuttingDown);
        await Assert.That(result.ReasonString).IsEqualTo("maintenance");
    }

    /// <summary>Verifies that the factories require their arguments.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Factories_RejectMissingOptionsAsync()
    {
        MqttServerLifetimeOptions? missing = null;

        await Assert.That(() => ServerCreate.MqttServer(BuildWithoutEndpoint, missing!)).Throws<ArgumentNullException>();
        await Assert.That(() => ServerCreate.MqttServerSignal(BuildWithoutEndpoint, missing!)).Throws<ArgumentNullException>();
        await Assert.That(static () => ServerCreate.MqttServer(null!, new MqttServerLifetimeOptions()))
            .Throws<ArgumentNullException>();
    }

    /// <summary>Builds options without a network endpoint.</summary>
    /// <param name="builder">The options builder.</param>
    /// <returns>The server options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttServerOptions BuildWithoutEndpoint(MqttServerOptionsBuilder builder) =>
        builder.WithoutDefaultEndpoint().Build();

    /// <summary>Runs a callback when it is disposed.</summary>
    /// <param name="release">The callback.</param>
    private sealed class Release(Action release) : IDisposable
    {
        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => release();
    }
}
