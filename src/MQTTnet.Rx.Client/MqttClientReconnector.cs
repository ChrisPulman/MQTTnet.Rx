// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Reconnects one client after every lost connection and reports the restored client.</summary>
/// <param name="client">The client to monitor.</param>
/// <param name="policy">Controls when the client tries again.</param>
/// <param name="timeProvider">The time source.</param>
/// <param name="report">Receives the client while it is connected.</param>
/// <param name="fail">Receives the failure that ended the attempts.</param>
/// <param name="cancellationToken">Stops the reconnection.</param>
internal sealed class MqttClientReconnector(
    IMqttClient client,
    MqttReconnectPolicy policy,
    TimeProvider timeProvider,
    Func<IMqttClient, CancellationToken, ValueTask> report,
    Func<Exception, CancellationToken, ValueTask> fail,
    CancellationToken cancellationToken) : IDisposable
{
    /// <summary>One while a report or a recovery is in progress.</summary>
    private int _active;

    /// <summary>The number of connections made since monitoring started.</summary>
    private int _connections;

    /// <summary>The connection that was reported last.</summary>
    private int _reported;

    /// <summary>One after the attempts for a lost connection ended without success.</summary>
    private int _exhausted;

    /// <inheritdoc/>
    public void Dispose()
    {
        client.ConnectedAsync -= OnConnectedAsync;
        client.DisconnectedAsync -= OnDisconnectedAsync;
    }

    /// <summary>Starts to observe the client without recovering lost connections yet.</summary>
    /// <returns><see langword="true"/> when the client is connected and the caller must report it.</returns>
    internal bool Attach()
    {
        Volatile.Write(ref _active, 1);
        client.ConnectedAsync += OnConnectedAsync;
        client.DisconnectedAsync += OnDisconnectedAsync;
        if (cancellationToken.IsCancellationRequested)
        {
            // The owner ended before the handlers were attached, so its disposal did not remove them.
            Dispose();
        }

        BeginReport();
        return client.IsConnected;
    }

    /// <summary>Starts to recover lost connections, including one that was lost since <see cref="Attach"/>.</summary>
    internal void Start()
    {
        if (client.Options is null)
        {
            // The client was never connected, so there is no connection to restore yet.
            Volatile.Write(ref _active, 0);
        }
        else if (!TryEnd())
        {
            _ = RecoverAsync();
        }
    }

    /// <summary>Gets the refusal that caused a failure.</summary>
    /// <param name="failure">The failure of a connection attempt.</param>
    /// <returns>The code returned by the broker, or <see langword="null"/>.</returns>
    private static MqttClientConnectResultCode? GetResultCode(Exception failure) =>
        failure is MqttClientConnectRejectedException { ConnectResult: { } result } ? result.ResultCode : null;

    /// <summary>Counts a new connection.</summary>
    /// <param name="args">The connection details.</param>
    /// <returns>A completed task.</returns>
    private Task OnConnectedAsync(MqttClientConnectedEventArgs args)
    {
        _ = Interlocked.Increment(ref _connections);
        return Task.CompletedTask;
    }

    /// <summary>Starts the recovery of a lost connection.</summary>
    /// <param name="args">The disconnection details.</param>
    /// <returns>A completed task.</returns>
    private Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs args)
    {
        // MQTTnet raises this event in the background, also for failed attempts, so it can arrive late.
        var isLateFailure = !args.ClientWasConnected && Volatile.Read(ref _exhausted) != 0;
        if (!isLateFailure && !IsReported() && TryBegin())
        {
            _ = RecoverAsync();
        }

        return Task.CompletedTask;
    }

    /// <summary>Connects and reports the client until it stays connected.</summary>
    /// <returns>A task that completes when the client was reported or the attempts ended.</returns>
    private async Task RecoverAsync()
    {
        try
        {
            do
            {
                await ConnectAsync().ConfigureAwait(false);
                BeginReport();
                await report(client, cancellationToken).ConfigureAwait(false);
            } while (!TryEnd());
        }
        catch (Exception exception)
        {
            Volatile.Write(ref _exhausted, 1);
            Volatile.Write(ref _active, 0);
            if (!cancellationToken.IsCancellationRequested)
            {
                await fail(exception, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Tries to connect until the client is connected or the policy ends the attempts.</summary>
    /// <returns>A task that completes when the client is connected.</returns>
    private async Task ConnectAsync()
    {
        var attempt = 0;
        while (true)
        {
            attempt++;
            await Task.Delay(TimerLimits.Limit(policy.GetDelay(attempt)), timeProvider, cancellationToken).ConfigureAwait(false);
            try
            {
                var connecting = client.Options is { } options
                    ? MqttClientConnector.EnsureConnectedAsync(client, options, timeProvider, cancellationToken)
                    : client.ReconnectAsync(cancellationToken);
                await connecting.ConfigureAwait(false);
                return;
            }
            catch (Exception exception) when (
                !cancellationToken.IsCancellationRequested
                && policy.AllowsRetry(new(attempt, exception, GetResultCode(exception))))
            {
                // The next iteration waits and tries again.
            }
        }
    }

    /// <summary>Marks the current connection as reported.</summary>
    private void BeginReport()
    {
        Volatile.Write(ref _exhausted, 0);
        Volatile.Write(ref _reported, Volatile.Read(ref _connections));
    }

    /// <summary>Determines whether the client is connected and that connection was reported.</summary>
    /// <returns><see langword="true"/> when there is nothing to recover.</returns>
    private bool IsReported() =>
        client.IsConnected && Volatile.Read(ref _reported) == Volatile.Read(ref _connections);

    /// <summary>Claims the recovery.</summary>
    /// <returns><see langword="true"/> when no report or recovery was in progress.</returns>
    private bool TryBegin() => Interlocked.CompareExchange(ref _active, 1, 0) == 0;

    /// <summary>Ends a report unless the connection was lost or replaced meanwhile.</summary>
    /// <returns><see langword="false"/> when the caller must recover the connection.</returns>
    private bool TryEnd()
    {
        Volatile.Write(ref _active, 0);
        return cancellationToken.IsCancellationRequested || IsReported() || !TryBegin();
    }
}
