// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Server;
using ReactiveUI.Primitives.Signals;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>
/// An in-memory session for view-model tests. Tests publish observations through <see cref="Outputs"/>, inspect <see cref="Calls"/> and
/// replace the handlers to delay or fail an operation.
/// </summary>
internal sealed class FakeToolkitSession : IToolkitSession
{
    /// <summary>Publishes the running broker.</summary>
    private readonly BehaviorSignal<EmbeddedBroker?> _brokerChanges = new(null);

    /// <summary>Stores the number of disposals.</summary>
    private int _disposeCount;

    /// <inheritdoc/>
    public EmbeddedBroker? Broker { get; private set; }

    /// <inheritdoc/>
    public IObservable<EmbeddedBroker?> BrokerChanges => _brokerChanges;

    /// <inheritdoc/>
    public IObservable<BrokerPacket> BrokerPackets => Outputs.BrokerPackets;

    /// <inheritdoc/>
    public IObservable<ClientPacket> ClientPackets => Outputs.ClientPackets;

    /// <inheritdoc/>
    public IObservable<ConnectionEvent> Connection => Outputs.Connection;

    /// <inheritdoc/>
    public ConnectAttempt? LastConnect { get; set; }

    /// <inheritdoc/>
    public LibraryLogLevel LibraryLogLevel
    {
        get => Outputs.LibraryLogLevel;
        set => Outputs.LibraryLogLevel = value;
    }

    /// <inheritdoc/>
    public IObservable<MqttLogEntry> Log => Outputs.Log;

    /// <inheritdoc/>
    public IObservable<ObservedMessage> Messages => Outputs.Messages;

    /// <inheritdoc/>
    public SubscriptionRegistry Subscriptions { get; } = new();

    /// <summary>Gets the calls in order, such as <c>Subscribe plant/#</c>.</summary>
    internal Recording<string> Calls { get; } = new();

    /// <summary>Gets the number of disposals.</summary>
    internal int DisposeCount => Volatile.Read(ref _disposeCount);

    /// <summary>Gets or sets the error of an asynchronous disposal.</summary>
    internal Exception? DisposeError { get; set; }

    /// <summary>Gets the sequences observed by the tested code.</summary>
    internal SessionOutputs Outputs { get; } = new(TimeProvider.System);

    /// <summary>Gets the published messages.</summary>
    internal Recording<MqttApplicationMessage> Published { get; } = new();

    /// <summary>Gets the connection requests.</summary>
    internal Recording<ConnectRequest> Requests { get; } = new();

    /// <summary>Gets or sets the behavior of every call. It receives the recorded text of the call.</summary>
    internal Func<string, CancellationToken, Task> OnCall { get; set; } = static (_, _) => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task ConnectAsync(ConnectRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        await RecordAsync("Connect", cancellationToken);
        Outputs.ReportConnection(ConnectionState.Connected, "Success", null, 0);
    }

    /// <inheritdoc/>
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        await RecordAsync("Disconnect", cancellationToken);
        Subscriptions.Clear();
        Outputs.ReportConnection(ConnectionState.Disconnected, "NormalDisconnection", null, 0);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _ = Interlocked.Increment(ref _disposeCount);
        Broker?.Server.Dispose();
        _brokerChanges.Dispose();
        Outputs.Dispose();
        Subscriptions.Dispose();
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return DisposeError is null ? ValueTask.CompletedTask : ValueTask.FromException(DisposeError);
    }

    /// <inheritdoc/>
    public async Task<TimeSpan> PingAsync(CancellationToken cancellationToken)
    {
        await RecordAsync("Ping", cancellationToken);
        return TimeSpan.FromMilliseconds(1);
    }

    /// <inheritdoc/>
    public async Task<MqttClientPublishResult> PublishAsync(MqttApplicationMessage message, CancellationToken cancellationToken)
    {
        Published.Add(message);
        await RecordAsync($"Publish {message.Topic}", cancellationToken);
        return new(null, MqttClientPublishReasonCode.Success, null, []);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task<MqttClientPublishResult> PublishWithoutLogAsync(MqttApplicationMessage message, CancellationToken cancellationToken) =>
        PublishAsync(message, cancellationToken);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task SendEnhancedAuthenticationExchangeDataAsync(EnhancedAuthenticationStepViewModel step, CancellationToken cancellationToken) =>
        RecordAsync($"Authenticate {step.ReasonCode}", cancellationToken);

    /// <inheritdoc/>
    public async Task StartEmbeddedServerAsync(EmbeddedBrokerOptions options, CancellationToken cancellationToken)
    {
        await RecordAsync($"StartBroker {options.Port}", cancellationToken);
        Broker = new(new MqttServerFactory().CreateMqttServer(new MqttServerOptionsBuilder().Build()), options, Outputs.Now);
        _brokerChanges.OnNext(Broker);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StartTwinCatBridgeAsync(TwinCatBridgeViewModel configuration, CancellationToken cancellationToken) =>
        RecordAsync("StartTwinCat", cancellationToken);

    /// <inheritdoc/>
    public async Task StopEmbeddedServerAsync(CancellationToken cancellationToken)
    {
        await RecordAsync("StopBroker", cancellationToken);
        Broker?.Server.Dispose();
        Broker = null;
        _brokerChanges.OnNext(null);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StopTwinCatBridgeAsync(CancellationToken cancellationToken) => RecordAsync("StopTwinCat", cancellationToken);

    /// <inheritdoc/>
    public async Task<SubscriptionEntry> SubscribeAsync(SubscriptionRequest request, CancellationToken cancellationToken)
    {
        await RecordAsync($"Subscribe {request.TopicFilter}", cancellationToken);
        return Subscriptions.Store(request, MqttClientSubscribeResultCode.GrantedQoS1);
    }

    /// <inheritdoc/>
    public async Task UnsubscribeAsync(string topicFilter, CancellationToken cancellationToken)
    {
        await RecordAsync($"Unsubscribe {topicFilter}", cancellationToken);
        Subscriptions.Remove(topicFilter);
    }

    /// <summary>Records a call and runs its configured behavior.</summary>
    /// <param name="call">The call text.</param>
    /// <param name="cancellationToken">The token passed to the session.</param>
    /// <returns>The configured behavior.</returns>
    private Task RecordAsync(string call, CancellationToken cancellationToken)
    {
        Calls.Add(call);
        return OnCall(call, cancellationToken);
    }
}
