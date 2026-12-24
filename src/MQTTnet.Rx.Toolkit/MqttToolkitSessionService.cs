// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit;

/// <summary>Manages Toolkit MQTT client and embedded broker sessions.</summary>
internal sealed partial class MqttToolkitSessionService : IToolkitSession
{
    /// <summary>Limits each step of the shutdown, so that closing the application stays quick.</summary>
    private static readonly TimeSpan ShutdownLimit = TimeSpan.FromSeconds(2);

    /// <summary>Runs the embedded broker.</summary>
    private readonly EmbeddedBrokerHost _broker;

    /// <summary>Cancels pending lifecycle changes during disposal.</summary>
    private readonly CancellationTokenSource _disposeCancellation = new();

    /// <summary>Serializes client and broker lifecycle changes.</summary>
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    /// <summary>Publishes everything the session observes.</summary>
    private readonly SessionOutputs _outputs;

    /// <summary>Supplies timestamps, delays and timeouts.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Tracks whether this instance has been disposed.</summary>
    private int _disposed;

    /// <summary>Stores the current connection, which can be waiting for an automatic reconnect.</summary>
    private ConnectionSupervisor? _supervisor;

    /// <summary>Initializes a new instance of the <see cref="MqttToolkitSessionService"/> class.</summary>
    internal MqttToolkitSessionService()
        : this(TimeProvider.System)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttToolkitSessionService"/> class.</summary>
    /// <param name="timeProvider">The clock used for timestamps, delays and timeouts.</param>
    internal MqttToolkitSessionService(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        _outputs = new(timeProvider);
        _broker = new(_outputs);
    }

    /// <inheritdoc/>
    public EmbeddedBroker? Broker => _broker.Current;

    /// <inheritdoc/>
    public IObservable<EmbeddedBroker?> BrokerChanges => _broker.Changes;

    /// <inheritdoc/>
    public IObservable<BrokerPacket> BrokerPackets => _outputs.BrokerPackets;

    /// <inheritdoc/>
    public IObservable<ClientPacket> ClientPackets => _outputs.ClientPackets;

    /// <inheritdoc/>
    public IObservable<ConnectionEvent> Connection => _outputs.Connection;

    /// <inheritdoc/>
    public ConnectAttempt? LastConnect { get; private set; }

    /// <inheritdoc/>
    public LibraryLogLevel LibraryLogLevel
    {
        get => _outputs.LibraryLogLevel;
        set => _outputs.LibraryLogLevel = value;
    }

    /// <inheritdoc/>
    public IObservable<MqttLogEntry> Log => _outputs.Log;

    /// <inheritdoc/>
    public IObservable<ObservedMessage> Messages => _outputs.Messages;

    /// <inheritdoc/>
    public SubscriptionRegistry Subscriptions { get; } = new();

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    /// <summary>Cancels pending lifecycle changes, sends DISCONNECT and releases the client and the embedded broker.</summary>
    /// <returns>A task representing asynchronous cleanup.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await _disposeCancellation.CancelAsync().ConfigureAwait(false);
        await _lifecycleGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        await ShutDownAsync(DisconnectCoreAsync).ConfigureAwait(false);
        await ShutDownAsync(_broker.StopAsync).ConfigureAwait(false);
#if WINDOWS
        StopTwinCatBridgeCore();
#endif
        _outputs.Dispose();
        _broker.Dispose();
        Subscriptions.Dispose();
        _ = _lifecycleGate.Release();
        _disposeCancellation.Dispose();
        _lifecycleGate.Dispose();
    }

    /// <inheritdoc/>
    public async Task ConnectAsync(ConnectRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var connection = new ClientConnection(request, Subscriptions, _outputs, _timeProvider);
        try
        {
            await RunLifecycleAsync(
                async token =>
                {
                    await DisconnectCoreAsync(token).ConfigureAwait(false);
                    var result = await OpenAsync(connection, 0, token).ConfigureAwait(false);
                    if (result.ResultCode != MqttClientConnectResultCode.Success)
                    {
                        throw new InvalidOperationException(
                            $"Connect failed: {MqttReasonDescriber.Describe(result.ResultCode, result.ReasonString, result.UserProperties)}.",
                            new MqttClientConnectRejectedException(result));
                    }

                    _supervisor = new(connection, Subscriptions, _outputs, _timeProvider, (attempt, stop) => ReopenAsync(connection, attempt, stop));
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DisconnectAsync(CancellationToken cancellationToken) => RunLifecycleAsync(DisconnectCoreAsync, cancellationToken);

    /// <inheritdoc/>
    public Task StartEmbeddedServerAsync(EmbeddedBrokerOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        return RunLifecycleAsync(
            async token =>
            {
                if (_broker.Current is { } running)
                {
                    if (running.Options == options)
                    {
                        return;
                    }

                    _outputs.Write(ToolkitLogLevel.Info, EmbeddedBrokerHost.LogSource, $"Restarting embedded broker on port {options.Port}.");
                    if (_supervisor is { } supervisor && _broker.Serves(supervisor.Connection.Options))
                    {
                        await DisconnectCoreAsync(token).ConfigureAwait(false);
                    }

                    await _broker.StopAsync(token).ConfigureAwait(false);
                }

                await _broker.StartAsync(options).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StopEmbeddedServerAsync(CancellationToken cancellationToken) => RunLifecycleAsync(_broker.StopAsync, cancellationToken);

    /// <summary>Sends DISCONNECT and waits until the embedded broker has removed the client.</summary>
    /// <param name="connection">The connection to close.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The asynchronous exchange.</returns>
    private async Task CloseAsync(ClientConnection connection, CancellationToken cancellationToken)
    {
        if (!connection.Client.IsConnected)
        {
            return;
        }

        // The broker must remove its session before the same client identifier can connect again.
        var departure = _broker.Serves(connection.Options)
            ? await _broker.WatchDepartureAsync(connection.ClientId).ConfigureAwait(false)
            : Task.CompletedTask;
        await connection.Client.DisconnectAsync(new(), cancellationToken).ConfigureAwait(false);
        await departure.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Closes the current connection while the caller owns the lifecycle gate.</summary>
    /// <param name="cancellationToken">Cancels waiting for the transport. The client is released in every case.</param>
    /// <returns>The asynchronous close.</returns>
    private async Task DisconnectCoreAsync(CancellationToken cancellationToken)
    {
#if WINDOWS
        StopTwinCatBridgeCore();
#endif
        if (_supervisor is not { } supervisor)
        {
            return;
        }

        var connection = supervisor.Connection;
        _supervisor = null;
        await supervisor.DisposeAsync().ConfigureAwait(false);
        try
        {
            await connection.ExchangeAsync("Disconnect", token => CloseAsync(connection, token), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The client is released anyway, so a transport failure must not keep the session connected.
            _outputs.Write(ToolkitLogLevel.Warning, ClientConnection.LogSource, $"The connection ended without a clean disconnect: {exception.Message}", exception);
        }
        finally
        {
            connection.Dispose();
            Subscriptions.Clear();
            _outputs.Write(ToolkitLogLevel.Info, ClientConnection.LogSource, "Disconnected.");
            _outputs.ReportConnection(ConnectionState.Disconnected, nameof(MqttClientDisconnectReason.NormalDisconnection), null, 0);
        }
    }

    /// <summary>Connects a client and publishes the outcome.</summary>
    /// <param name="connection">The connection to open.</param>
    /// <param name="attempt">The automatic reconnect attempt, or zero.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The broker's answer.</returns>
    private async Task<MqttClientConnectResult> OpenAsync(ClientConnection connection, int attempt, CancellationToken cancellationToken)
    {
        _outputs.ReportConnection(ConnectionState.Connecting, "Requested", null, attempt);
        MqttClientConnectResult result;
        try
        {
            result = await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _outputs.Connection.OnNext(new(_outputs.Now, ConnectionState.Disconnected, "ConnectFailed", null, attempt) { Error = exception });
            throw;
        }

        LastConnect = new(_outputs.Now, connection.Options, result) { RequestedKeepAlive = connection.RequestedKeepAlive };
        var accepted = result.ResultCode == MqttClientConnectResultCode.Success;
        if (accepted)
        {
            _outputs.Write(ToolkitLogLevel.Info, ClientConnection.LogSource, $"Connected as {connection.ClientId}; result {result.ResultCode}.");
            var differences = NegotiatedSession.DescribeDifferences(NegotiatedSession.Compare(LastConnect));
            if (differences.Length != 0)
            {
                _outputs.Write(ToolkitLogLevel.Info, ClientConnection.LogSource, $"The broker changes or limits these values. {differences}.");
            }
        }

        _outputs.ReportConnection(
            accepted ? ConnectionState.Connected : ConnectionState.Disconnected,
            result.ResultCode.ToString(),
            result.ReasonString,
            attempt);
        return result;
    }

    /// <summary>Restores a lost connection and its subscriptions.</summary>
    /// <param name="connection">The connection to restore.</param>
    /// <param name="attempt">The attempt number.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The failure, or null when the connection was restored.</returns>
    private async Task<MqttReconnectContext?> ReopenAsync(ClientConnection connection, int attempt, CancellationToken cancellationToken)
    {
        try
        {
            var result = await OpenAsync(connection, attempt, cancellationToken).ConfigureAwait(false);
            if (result.ResultCode != MqttClientConnectResultCode.Success)
            {
                var reason = MqttReasonDescriber.Describe(result.ResultCode, result.ReasonString, result.UserProperties);
                _outputs.Write(ToolkitLogLevel.Warning, ClientConnection.LogSource, $"Reconnect attempt {attempt} failed: {reason}.");
                return new(attempt, null, result.ResultCode);
            }

            await RestoreSubscriptionsAsync(connection, result.IsSessionPresent, cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _outputs.Write(ToolkitLogLevel.Warning, ClientConnection.LogSource, $"Reconnect attempt {attempt} failed: {exception.Message}", exception);
            return new(attempt, exception, null);
        }
    }

    /// <summary>Runs a lifecycle change after earlier changes have finished.</summary>
    /// <param name="change">The lifecycle change.</param>
    /// <param name="cancellationToken">Cancels waiting and the change.</param>
    /// <returns>The asynchronous change.</returns>
    /// <exception cref="ObjectDisposedException">The session has been disposed.</exception>
    private async Task RunLifecycleAsync(Func<CancellationToken, Task> change, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeCancellation.Token);
        await _lifecycleGate.WaitAsync(cancellation.Token).ConfigureAwait(false);
        try
        {
            await change(cancellation.Token).ConfigureAwait(false);
        }
        finally
        {
            _ = _lifecycleGate.Release();
        }
    }

    /// <summary>Runs one shutdown step within the shutdown limit and logs its failure.</summary>
    /// <param name="step">The shutdown step.</param>
    /// <returns>The asynchronous step.</returns>
    private async Task ShutDownAsync(Func<CancellationToken, Task> step)
    {
        using var limit = new CancellationTokenSource(ShutdownLimit, _timeProvider);
        try
        {
            await step(limit.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _outputs.Write(ToolkitLogLevel.Warning, "Toolkit", $"The shutdown was not complete: {exception.Message}", exception);
        }
    }
}
