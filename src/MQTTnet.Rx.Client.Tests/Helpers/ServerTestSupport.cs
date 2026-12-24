// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using MQTTnet.Server;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using ReactiveUI.Primitives.Async;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Creates brokers, clients and temporary stores for server tests.</summary>
internal static class ServerTestSupport
{
    /// <summary>The upper bound for one asynchronous step.</summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The delay between two checks of a condition.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>Creates a server without a network endpoint.</summary>
    /// <returns>The stopped server.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static MqttServer CreateServer() =>
        new MqttServerFactory().CreateMqttServer(new MqttServerOptionsBuilder().WithoutDefaultEndpoint().Build());

    /// <summary>Creates a server that listens on a loopback port.</summary>
    /// <param name="port">The loopback port.</param>
    /// <returns>The stopped server.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static MqttServer CreateServer(int port) => CreateServer(port, static _ => { });

    /// <summary>Creates a configured server that listens on a loopback port.</summary>
    /// <param name="port">The loopback port.</param>
    /// <param name="configure">Configures the server options.</param>
    /// <returns>The stopped server.</returns>
    internal static MqttServer CreateServer(int port, Action<MqttServerOptionsBuilder> configure)
    {
        var builder = new MqttServerOptionsBuilder().WithLoopbackEndpoint(port);
        configure(builder);
        return new MqttServerFactory().CreateMqttServer(builder.Build());
    }

    /// <summary>Connects a client to a loopback broker.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <returns>The connected client.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task<IMqttClient> ConnectAsync(int port, string clientId) =>
        ConnectAsync(port, clientId, static _ => { });

    /// <summary>Connects a configured client to a loopback broker.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="configure">Configures the client options.</param>
    /// <returns>The connected client.</returns>
    internal static async Task<IMqttClient> ConnectAsync(
        int port,
        string clientId,
        Action<MqttClientOptionsBuilder> configure)
    {
        var client = new MqttClientFactory().CreateMqttClient();
        try
        {
            var builder = new MqttClientOptionsBuilder()
                .WithTcpServer(IPAddress.Loopback.ToString(), port)
                .WithClientId(clientId);
            configure(builder);
            using var cancellation = new CancellationTokenSource(Timeout);
            _ = await client.ConnectAsync(builder.Build(), cancellation.Token).ConfigureAwait(false);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Subscribes to a server factory and waits for the running server.</summary>
    /// <param name="servers">The server factory sequence.</param>
    /// <returns>The running server and the subscription that owns it.</returns>
    /// <remarks>Disposing the subscription waits until the server stopped and saved its state.</remarks>
    internal static async Task<(MqttServer Server, IDisposable Subscription)> StartAsync(
        IObservable<(MqttServer Server, MqttServerSession Disposable)> servers)
    {
        var started = new TaskCompletionSource<MqttServerSession>(TaskCreationOptions.RunContinuationsAsynchronously);
        var subscription = servers.Subscribe(
            value => _ = started.TrySetResult(value.Disposable),
            exception => _ = started.TrySetException(exception));
        var session = await started.Task.WaitAsync(Timeout).ConfigureAwait(false);
        return (session.Server, new MultipleDisposable(session, subscription));
    }

    /// <summary>Subscribes to an asynchronous server factory and waits for the running server.</summary>
    /// <param name="servers">The server factory sequence.</param>
    /// <returns>The running server and the subscription that owns it.</returns>
    internal static async Task<(MqttServer Server, IAsyncDisposable Subscription)> StartAsync(
        IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> servers)
    {
        var started = new TaskCompletionSource<MqttServer>(TaskCreationOptions.RunContinuationsAsynchronously);
        var subscription = await servers.SubscribeAsync(
            (value, cancellationToken) =>
            {
                _ = started.TrySetResult(value.Server);
                return ValueTask.CompletedTask;
            },
            (exception, cancellationToken) =>
            {
                _ = started.TrySetException(exception);
                return ValueTask.CompletedTask;
            },
            result =>
            {
                _ = started.TrySetException(result.Exception ?? new InvalidOperationException("The factory completed."));
                return ValueTask.CompletedTask;
            },
            CancellationToken.None).ConfigureAwait(false);
        return (await started.Task.WaitAsync(Timeout).ConfigureAwait(false), subscription);
    }

    /// <summary>Disconnects a client and waits until the broker has released its session.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="client">The client.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The broker releases sessions by client identifier. A client that connects again before the release would lose its new
    /// session.
    /// </remarks>
    internal static async Task DisconnectAsync(MqttServer server, IMqttClient client)
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.ClientDisconnectedAsync += eventArgs =>
        {
            if (eventArgs.ClientId == client.Options.ClientId)
            {
                _ = released.TrySetResult();
            }

            return Task.CompletedTask;
        };
        await client.DisconnectAsync().ConfigureAwait(false);
        await released.Task.WaitAsync(Timeout).ConfigureAwait(false);
    }

    /// <summary>Waits until a condition holds.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns>A task that completes when the condition holds.</returns>
    internal static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var cancellation = new CancellationTokenSource(Timeout);
        while (!condition())
        {
            await Task.Delay(PollInterval, cancellation.Token).ConfigureAwait(false);
        }
    }
}
