// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>A session with a running embedded broker and clients of other applications.</summary>
/// <param name="session">The session.</param>
internal sealed class BrokerScenario(MqttToolkitSessionService session) : IAsyncDisposable
{
    /// <summary>Stores the clients.</summary>
    private readonly List<IMqttClient> _clients = [];

    /// <summary>Gets the monitor of the broker.</summary>
    internal BrokerMonitor Monitor => session.Broker!.Monitor!;

    /// <summary>Gets the port of the broker.</summary>
    internal int Port => session.Broker!.Options.Port;

    /// <summary>Gets the session.</summary>
    internal MqttToolkitSessionService Session => session;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }

        await session.DisposeAsync();
    }

    /// <summary>Starts a broker on a free loopback port.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="timeProvider">The clock of the session.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The running broker.</returns>
    internal static async Task<BrokerScenario> StartAsync(BrokerSettings settings, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var session = new MqttToolkitSessionService(timeProvider);
        await session.StartEmbeddedServerAsync(CreateOptions(settings), cancellationToken);
        return new(session);
    }

    /// <summary>Creates options for a free loopback port.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static EmbeddedBrokerOptions CreateOptions(BrokerSettings settings) =>
        new(LoopbackBroker.FindPort(), BrokerBindScope.Loopback, null) { Settings = settings };

    /// <summary>Creates a client that is disposed with this scenario.</summary>
    /// <returns>The client.</returns>
    internal IMqttClient CreateClient()
    {
        var client = new MqttClientFactory().CreateMqttClient();
        _clients.Add(client);
        return client;
    }

    /// <summary>Connects a client.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="configure">Changes the client options.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The connected client.</returns>
    internal async Task<IMqttClient> ConnectAsync(string clientId, Action<MqttClientOptionsBuilder> configure, CancellationToken cancellationToken)
    {
        var client = CreateClient();
        var builder = LoopbackBroker.CreateOptions(Port).WithClientId(clientId);
        configure(builder);
        _ = await client.ConnectAsync(builder.Build(), cancellationToken);
        return client;
    }

    /// <summary>Waits until the broker reaches a state.</summary>
    /// <param name="matches">Identifies the state.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The state.</returns>
    internal async Task<BrokerSnapshot> WaitForAsync(Predicate<BrokerSnapshot> matches, CancellationToken cancellationToken)
    {
        var snapshot = BrokerSnapshot.Empty;
        await Polling.WaitUntilAsync(
            async () =>
            {
                snapshot = await Monitor.CaptureAsync(string.Empty);
                return matches(snapshot);
            },
            cancellationToken);
        return snapshot;
    }
}
