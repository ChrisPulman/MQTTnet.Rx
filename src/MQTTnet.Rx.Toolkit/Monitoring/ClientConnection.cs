// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Owns one MQTT client from the first connect request until it is closed, including automatic reconnects.</summary>
internal sealed class ClientConnection : IDisposable
{
    /// <summary>Log source used for client events.</summary>
    internal const string LogSource = "Client";

    /// <summary>Message source used for application messages received by the client.</summary>
    internal const string MessageSource = "Client received";

    /// <summary>Resolves the topic aliases defined by the broker.</summary>
    private readonly InboundTopicAliasMap _aliases = new();

    /// <summary>Counts the received messages per subscription.</summary>
    private readonly SubscriptionRegistry _registry;

    /// <summary>Receives everything observed on the connection.</summary>
    private readonly SessionOutputs _outputs;

    /// <summary>Stores what was requested for the connection.</summary>
    private readonly ConnectRequest _request;

    /// <summary>Stores the event subscriptions.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Supplies timestamps and timeouts.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Completes when the current connection ends.</summary>
    private TaskCompletionSource<MqttClientDisconnectedEventArgs> _ended = CreateEnded();

    /// <summary>Initializes a new instance of the <see cref="ClientConnection"/> class.</summary>
    /// <param name="request">The requested connection.</param>
    /// <param name="registry">The subscriptions of the session.</param>
    /// <param name="outputs">The outputs of the session.</param>
    /// <param name="timeProvider">The clock used for timestamps and timeouts.</param>
    internal ClientConnection(ConnectRequest request, SubscriptionRegistry registry, SessionOutputs outputs, TimeProvider timeProvider)
    {
        _request = request;
        _registry = registry;
        _outputs = outputs;
        _timeProvider = timeProvider;
        Client = new MqttClientFactory(new MqttNetLogBridge(outputs, "MQTTnet client")).CreateMqttClient().UseServerKeepAlive();
        ClientId = request.Options.ClientId;
        RequestedKeepAlive = request.Options.KeepAlivePeriod;
        Hook();
    }

    /// <summary>Gets the limits and features that the broker announced for the current connection.</summary>
    internal MqttServerCapabilities Capabilities { get; private set; } = new();

    /// <summary>Gets the MQTT client. It stays the same instance across automatic reconnects.</summary>
    internal IMqttClient Client { get; }

    /// <summary>Gets the client identifier in use, which the broker can assign.</summary>
    internal string ClientId { get; private set; }

    /// <summary>Gets a task that supplies the reason when the connection is lost.</summary>
    internal Task<MqttClientDisconnectedEventArgs> Ended => _ended.Task;

    /// <summary>Gets the requested client options.</summary>
    internal MqttClientOptions Options => _request.Options;

    /// <summary>Gets the requested keep alive. The options hold the value of the broker while the client is connected.</summary>
    internal TimeSpan RequestedKeepAlive { get; }

    /// <summary>Gets the policy applied after the connection is lost.</summary>
    internal MqttReconnectPolicy? ReconnectPolicy => _request.ReconnectPolicy;

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscriptions.Dispose();
        Client.Dispose();
        _request.Resources?.Dispose();
    }

    /// <summary>Connects the client and waits for the broker's answer.</summary>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The broker's answer.</returns>
    internal async Task<MqttClientConnectResult> OpenAsync(CancellationToken cancellationToken)
    {
        _aliases.Reset();
        (Options.EnhancedAuthenticationHandler as ScriptedEnhancedAuthenticationHandler)?.Reset();
        _ended = CreateEnded();
        var result = await ExchangeAsync("Connect", token => Client.ConnectAsync(Options, token), cancellationToken).ConfigureAwait(false);
        Capabilities = result.ToServerCapabilities();
        if (!string.IsNullOrEmpty(result.AssignedClientIdentifier))
        {
            ClientId = result.AssignedClientIdentifier;
        }

        return result;
    }

    /// <summary>Runs one broker exchange within the timeout of the client options.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="operation">The operation name used in a timeout message.</param>
    /// <param name="exchange">The exchange to run.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The result of the exchange.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task<T> ExchangeAsync<T>(string operation, Func<CancellationToken, Task<T>> exchange, CancellationToken cancellationToken) =>
        OperationDeadline.RunAsync(operation, Options.Timeout, _timeProvider, exchange, cancellationToken);

    /// <summary>Runs one broker exchange without a result within the timeout of the client options.</summary>
    /// <param name="operation">The operation name used in a timeout message.</param>
    /// <param name="exchange">The exchange to run.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The asynchronous exchange.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task ExchangeAsync(string operation, Func<CancellationToken, Task> exchange, CancellationToken cancellationToken) =>
        ExchangeAsync(
            operation,
            async token =>
            {
                await exchange(token).ConfigureAwait(false);
                return true;
            },
            cancellationToken);

    /// <summary>Creates the source that completes when a connection ends.</summary>
    /// <returns>The completion source.</returns>
    private static TaskCompletionSource<MqttClientDisconnectedEventArgs> CreateEnded() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Connects the client events to the session outputs.</summary>
    private void Hook()
    {
        _subscriptions.Add(Client.ApplicationMessageReceived().SubscribePrimitives(OnMessage));
        _subscriptions.Add(Client.InspectPacket().SubscribePrimitives(args =>
            _outputs.ClientPackets.OnNext(new(_outputs.Now, args.Direction, Options.ProtocolVersion, args.Buffer))));
        _subscriptions.Add(Client.Disconnected().SubscribePrimitives(args =>
        {
            // MQTTnet also raises this event after a failed attempt, which its caller already reports.
            if (args.ClientWasConnected)
            {
                _ = _ended.TrySetResult(args);
            }
        }));
    }

    /// <summary>Publishes a received message with its complete topic.</summary>
    /// <param name="args">The received message.</param>
    private void OnMessage(MqttApplicationMessageReceivedEventArgs args)
    {
        var message = _outputs.Snapshot(args.ApplicationMessage, MessageSource);
        if (!_aliases.TryResolve(message.TopicAlias, message.Topic, out var topic))
        {
            _outputs.Write(ToolkitLogLevel.Warning, LogSource, $"The broker used topic alias {message.TopicAlias} without defining it.");
        }

        _registry.CountMessage(topic);
        _outputs.ReportMessage(new(message with { Topic = topic }, MessageOrigin.Client, null, null));
    }
}
