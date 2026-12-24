// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Security;
using MQTTnet.Rx.Toolkit.SystemTopics;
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

    /// <summary>Reports the packets of the broker clients.</summary>
    private readonly BrokerConnectionLog _connections = new(outputs);

    /// <summary>Stores the server certificate of the running broker.</summary>
    private CertificateSet? _certificates;

    /// <summary>Completes when the watched client has left the broker.</summary>
    private TaskCompletionSource? _departure;

    /// <summary>Stops the running broker and saves its retained messages.</summary>
    private MqttServerSession? _session;

    /// <summary>Stores the client identifier watched by <see cref="_departure"/>.</summary>
    private string? _watchedClientId;

    /// <summary>Gets the running broker, or null while it is stopped.</summary>
    internal EmbeddedBroker? Current { get; private set; }

    /// <summary>Gets the running broker, followed by each start and stop.</summary>
    internal IObservable<EmbeddedBroker?> Changes => _changes;

    /// <inheritdoc/>
    public void Dispose()
    {
        _certificates?.Dispose();
        _changes.OnCompleted();
        _changes.Dispose();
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
        BrokerMonitor? monitor = null;
        var certificates = new CertificateSet();
        var started = new TaskCompletionSource<MqttServerSession>(TaskCreationOptions.RunContinuationsAsynchronously);
        MqttServerSession session;
        try
        {
            var lifetime = new MqttServerLifetimeOptions
            {
                ConfigureBeforeStart = server =>
                {
                    MultipleDisposable resources = [];
                    Hook(server, resources);
                    options.Prepare?.Invoke(server);
                    var services = new BrokerServices(server, options.Settings, outputs);
                    monitor = services.Monitor;
                    resources.Add(services);

                    // The log is the last handler, so that it knows the decision of the others.
                    resources.Add(server.ValidatingConnection().SubscribePrimitives(_connections.Report));
                    return resources;
                },
                Logger = new MqttNetLogBridge(outputs, "MQTTnet broker"),
                RetainedMessageStore = options.Settings.RetainedMessageFile is { } path ? new FileMqttRetainedMessageStore(path) : null,
            };
            _ = Create.MqttServer(builder => options.Build(builder, certificates, Socket.OSSupportsIPv6), lifetime)
                .SubscribePrimitives(item => started.SetResult(item.Disposable), started.SetException);
            session = await started.Task.ConfigureAwait(false);
        }
        catch
        {
            certificates.Dispose();
            throw;
        }

        _certificates = certificates;
        _session = session;
        Current = new(session.Server, options, outputs.Now) { Monitor = monitor };
        outputs.Write(ToolkitLogLevel.Info, LogSource, $"Embedded MQTTnet.Rx.Server started on {options.Describe()}.");
        if (options.GetExposureWarning() is { } warning)
        {
            outputs.Write(ToolkitLogLevel.Warning, LogSource, warning);
        }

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
            await _session!.DisposeAsync().AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _certificates!.Dispose();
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
            IPEndPoint endpoint => broker.Options.Uses(endpoint.Port) && IPAddress.IsLoopback(endpoint.Address),
            DnsEndPoint endpoint => broker.Options.Uses(endpoint.Port) && IsLoopbackName(endpoint.Host),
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
    /// <param name="resources">Receives the event subscriptions.</param>
    private void Hook(MqttServer server, MultipleDisposable resources)
    {
        resources.Add(server.InterceptingPublish().SubscribePrimitives(args =>
        {
            // The system topics of the Toolkit are no traffic of a client.
            if (args.ClientId != SystemTopicPublisher.SenderId)
            {
                outputs.ReportMessage(new(outputs.Snapshot(args.ApplicationMessage, MessageSource), MessageOrigin.Broker, args.ClientId, args.UserName));
            }
        }));
        resources.Add(server.InterceptingInboundPacket().SubscribePrimitives(args => _connections.Report(MqttPacketFlowDirection.Inbound, args)));
        resources.Add(server.InterceptingOutboundPacket().SubscribePrimitives(args => _connections.Report(MqttPacketFlowDirection.Outbound, args)));
        resources.Add(server.ClientConnected().SubscribePrimitives(args =>
            outputs.Write(ToolkitLogLevel.Info, ServerSource, $"Client connected: {args.ClientId}.")));
        resources.Add(server.ClientDisconnected().SubscribePrimitives(args =>
        {
            outputs.Write(ToolkitLogLevel.Info, ServerSource, $"Client disconnected: {args.ClientId}.");
            _connections.Forget(args.ClientId);
            if (string.Equals(args.ClientId, _watchedClientId, StringComparison.Ordinal))
            {
                _ = _departure?.TrySetResult();
            }
        }));
        resources.Add(server.InterceptingSubscription().SubscribePrimitives(args =>
            outputs.Write(ToolkitLogLevel.Info, ServerSource, $"Subscription requested by {args.ClientId}: {args.TopicFilter.Topic}.")));
    }
}
