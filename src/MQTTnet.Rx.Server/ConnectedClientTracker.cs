// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Reports the connected clients after every connection change.</summary>
/// <remarks>The broker never waits for a reader. Changes that happen during a read are combined.</remarks>
internal sealed class ConnectedClientTracker : IServerTracker<IReadOnlyList<MqttClientStatusProperties>>
{
    /// <summary>Holds at most one request to read the clients.</summary>
    private readonly Channel<bool> _changes = System.Threading.Channels.Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });

    /// <summary>The observed broker.</summary>
    private readonly MqttServer _server;

    /// <summary>Initializes a new instance of the <see cref="ConnectedClientTracker"/> class.</summary>
    /// <param name="server">The observed broker.</param>
    internal ConnectedClientTracker(MqttServer server)
    {
        _server = server;
        _ = _changes.Writer.TryWrite(true);
        server.ClientConnectedAsync += OnChangedAsync;
        server.ClientDisconnectedAsync += OnChangedAsync;
        server.StartedAsync += OnChangedAsync;
        server.StoppedAsync += OnChangedAsync;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.ClientConnectedAsync -= OnChangedAsync;
        _server.ClientDisconnectedAsync -= OnChangedAsync;
        _server.StartedAsync -= OnChangedAsync;
        _server.StoppedAsync -= OnChangedAsync;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<IReadOnlyList<MqttClientStatusProperties>> ReadAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var _ in _changes.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            var clients = await BrokerStatusReader.ReadClientsAsync(_server).ConfigureAwait(false);
            var properties = new List<MqttClientStatusProperties>(clients.Count);
            foreach (var client in clients)
            {
                properties.Add(client.Properties());
            }

            yield return properties;
        }
    }

    /// <summary>Requests a new read.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    private Task OnChangedAsync(EventArgs eventArgs)
    {
        _ = _changes.Writer.TryWrite(true);
        return Task.CompletedTask;
    }
}
