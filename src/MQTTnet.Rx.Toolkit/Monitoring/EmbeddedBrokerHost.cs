// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Starts and stops the embedded broker and reports its traffic.</summary>
/// <param name="outputs">The outputs of the session.</param>
internal sealed class EmbeddedBrokerHost(SessionOutputs outputs) : IDisposable
{
    /// <summary>Message source used for application messages received by the broker.</summary>
    internal const string MessageSource = "Broker ingress";

    /// <summary>Log source used for broker lifecycle events.</summary>
    internal const string LogSource = "Broker";

    /// <summary>Log source used for events caused by broker clients.</summary>
    private const string ServerSource = "Server";

    /// <summary>Publishes the running broker after each start and stop.</summary>
    private readonly SerializedSignal<EmbeddedBroker?> _changes = new(new BehaviorSignal<EmbeddedBroker?>(null));

    /// <summary>Stores the event subscriptions of the running broker.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Completes when the watched client has left the broker.</summary>
    private TaskCompletionSource? _departure;

    /// <summary>Stores the client identifier watched by <see cref="_departure"/>.</summary>
    private string? _watchedClientId;

    /// <summary>Gets the running broker, or null while it is stopped.</summary>
    internal EmbeddedBroker? Current { get; private set; }

    /// <summary>Gets the running broker, followed by each start and stop.</summary>
    internal IObservable<EmbeddedBroker?> Changes => _changes;

    /// <inheritdoc/>
    public void Dispose()
    {
        _changes.OnCompleted();
        _changes.Dispose();
        _subscriptions.Dispose();
    }

    /// <summary>Gets the IPv6 address that matches a bind scope.</summary>
    /// <param name="scope">The bind scope.</param>
    /// <param name="isIPv6Supported">Whether the host supports IPv6.</param>
    /// <returns>The address, or <see cref="IPAddress.None"/> to disable the IPv6 listener.</returns>
    internal static IPAddress GetIPv6Address(BrokerBindScope scope, bool isIPv6Supported) =>
        (isIPv6Supported, scope) switch
        {
            (false, _) => IPAddress.None,
            (true, BrokerBindScope.Loopback) => IPAddress.IPv6Loopback,
            _ => IPAddress.IPv6Any,
        };

    /// <summary>Starts a broker. The caller stops a running broker first.</summary>
    /// <param name="options">The broker options.</param>
    /// <returns>The asynchronous start.</returns>
    internal async Task StartAsync(EmbeddedBrokerOptions options)
    {
        var builder = new MqttServerOptionsBuilder()
            .WithDefaultEndpoint()
            .WithDefaultEndpointPort(options.Port)
            .WithDefaultEndpointBoundIPAddress(options.Scope == BrokerBindScope.Loopback ? IPAddress.Loopback : IPAddress.Any)
            .WithDefaultEndpointBoundIPV6Address(GetIPv6Address(options.Scope, Socket.OSSupportsIPv6));
        options.Configure?.Invoke(builder);
        var server = new MqttServerFactory().CreateMqttServer(builder.Build());
        try
        {
            Hook(server);
            options.Prepare?.Invoke(server);
            await server.StartAsync().ConfigureAwait(false);
        }
        catch
        {
            _subscriptions.Clear();
            server.Dispose();
            throw;
        }

        Current = new(server, options, outputs.Now);
        outputs.Write(ToolkitLogLevel.Info, LogSource, $"Embedded MQTTnet.Rx.Server started on port {options.Port}.");
        _changes.OnNext(Current);
    }

    /// <summary>Stops the running broker and disconnects its clients.</summary>
    /// <param name="cancellationToken">Cancels waiting for the clients. The broker is released in every case.</param>
    /// <returns>The asynchronous stop.</returns>
    internal async Task StopAsync(CancellationToken cancellationToken)
    {
        if (Current is not { } broker)
        {
            return;
        }

        Current = null;
        _changes.OnNext(null);
        try
        {
            await broker.Server.StopAsync(new()).WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _subscriptions.Clear();
            broker.Server.Dispose();
            _ = _departure?.TrySetResult();
        }

        outputs.Write(ToolkitLogLevel.Info, LogSource, "Embedded MQTTnet.Rx.Server stopped.");
    }

    /// <summary>Determines whether a client connects to the running broker.</summary>
    /// <param name="options">The client options.</param>
    /// <returns><see langword="true"/> when the options address the embedded broker.</returns>
    internal bool Serves(MqttClientOptions options)
    {
        if (Current is not { } broker || options.ChannelOptions is not MqttClientTcpOptions tcp)
        {
            return false;
        }

        return tcp.RemoteEndpoint switch
        {
            IPEndPoint endpoint => endpoint.Port == broker.Options.Port && IPAddress.IsLoopback(endpoint.Address),
            DnsEndPoint endpoint => endpoint.Port == broker.Options.Port && IsLoopbackName(endpoint.Host),
            _ => false,
        };
    }

    /// <summary>Starts watching for the moment when the broker has removed a client.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <returns>A task that supplies the departure task.</returns>
    internal async Task<Task> WatchDepartureAsync(string clientId)
    {
        var departure = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _watchedClientId = clientId;
        _departure = departure;
        foreach (var client in await Current!.Server.GetClientsAsync().ConfigureAwait(false))
        {
            if (string.Equals(client.Id, clientId, StringComparison.Ordinal))
            {
                return departure.Task;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>Determines whether a host name or a literal address identifies this computer.</summary>
    /// <param name="host">The host.</param>
    /// <returns><see langword="true"/> for the loopback interface.</returns>
    private static bool IsLoopbackName(string host) => IPAddress.TryParse(host, out var address)
        ? IPAddress.IsLoopback(address)
        : string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase);

    /// <summary>Connects the server events to the session outputs.</summary>
    /// <param name="server">The server that is about to start.</param>
    private void Hook(MqttServer server)
    {
        _subscriptions.Add(server.InterceptingPublish().SubscribePrimitives(args => outputs.ReportMessage(new(
            outputs.Snapshot(args.ApplicationMessage, MessageSource),
            MessageOrigin.Broker,
            args.ClientId,
            args.UserName))));
        _subscriptions.Add(server.InterceptingInboundPacket().SubscribePrimitives(args =>
            outputs.BrokerPackets.OnNext(new(outputs.Now, MqttPacketFlowDirection.Inbound, args.ClientId, args.Packet))));
        _subscriptions.Add(server.InterceptingOutboundPacket().SubscribePrimitives(args =>
            outputs.BrokerPackets.OnNext(new(outputs.Now, MqttPacketFlowDirection.Outbound, args.ClientId, args.Packet))));
        _subscriptions.Add(server.ClientConnected().SubscribePrimitives(args =>
            outputs.Write(ToolkitLogLevel.Info, ServerSource, $"Client connected: {args.ClientId}.")));
        _subscriptions.Add(server.ClientDisconnected().SubscribePrimitives(args =>
        {
            outputs.Write(ToolkitLogLevel.Info, ServerSource, $"Client disconnected: {args.ClientId}.");
            if (string.Equals(args.ClientId, _watchedClientId, StringComparison.Ordinal))
            {
                _ = _departure?.TrySetResult();
            }
        }));
        _subscriptions.Add(server.InterceptingSubscription().SubscribePrimitives(args =>
            outputs.Write(ToolkitLogLevel.Info, ServerSource, $"Subscription requested by {args.ClientId}: {args.TopicFilter.Topic}.")));
    }
}
