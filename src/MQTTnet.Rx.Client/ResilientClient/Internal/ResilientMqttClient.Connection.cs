// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.Logger;
using MQTTnet.Exceptions;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Contains the connection maintenance of the resilient MQTT client.</summary>
internal sealed partial class ResilientMqttClient
{
    /// <summary>The shortest wait between two connection checks, which prevents a busy loop.</summary>
    private static readonly TimeSpan ShortestCheckInterval = TimeSpan.FromMilliseconds(1);

    /// <summary>Counts the connection attempts that failed since the last connection.</summary>
    private int _failedConnectAttempts;

    /// <summary>The delay before the next attempt, or <see langword="null"/> when no attempt follows.</summary>
    private TimeSpan? _reconnectDelay;

    /// <summary>Indicates whether the reconnect policy ended the run.</summary>
    private volatile bool _hasGivenUp;

    /// <summary>The connection state that the observers know.</summary>
    private bool _reportedConnectionState;

    /// <summary>Completes when the underlying client has closed its connection. It is <see langword="null"/> without one.</summary>
    private TaskCompletionSource? _connectionClosed;

    /// <summary>The largest packet that the server accepts, or 0 when it has no limit.</summary>
    private uint _maximumPacketSize;

    /// <summary>Gets the time between two connection checks.</summary>
    /// <param name="options">The client options.</param>
    /// <returns>The configured interval, or the nearest supported one.</returns>
    internal static TimeSpan GetCheckInterval(ResilientMqttClientOptions options) =>
        options.ConnectionCheckInterval < ShortestCheckInterval ? ShortestCheckInterval : TimerLimits.Limit(options.ConnectionCheckInterval);

    /// <summary>Maintains the connection until cancellation is requested or the reconnect policy gives up.</summary>
    /// <param name="cancellationToken">Ends the maintenance.</param>
    /// <returns>A task that completes when the maintenance ended.</returns>
    internal async Task MaintainConnectionAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested && !_hasGivenUp)
            {
                await TryMaintainConnectionAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            _logger.Error(exception, "Error exception while maintaining connection.");
        }
    }

    /// <summary>Connects the client when it is not connected.</summary>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The outcome. A failed attempt is reported to the observers and returned as
    /// <see cref="ReconnectionResult.NotConnected"/>.</returns>
    /// <exception cref="MqttClientConnectRejectedException">The server refused the connection. The exception is handled inside this method.</exception>
    internal async Task<ReconnectionResult> ReconnectIfRequiredAsync(CancellationToken cancellationToken)
    {
        if (InternalClient.IsConnected)
        {
            return ReconnectionResult.StillConnected;
        }

        // A publisher of the lost connection must not send before the subscriptions of the new one are restored.
        _ = StopPublishing();
        MqttClientConnectResult? connectResult = null;
        try
        {
            connectResult = await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (connectResult.ResultCode != MqttClientConnectResultCode.Success)
            {
                throw new MqttClientConnectRejectedException(connectResult);
            }

            _failedConnectAttempts = 0;
            _maximumPacketSize = connectResult.MaximumPacketSize.GetValueOrDefault();
            return connectResult.IsSessionPresent
                ? ReconnectionResult.Recovered
                : ReconnectionResult.Reconnected;
        }
        catch (Exception exception)
        {
            _reconnectDelay = GetReconnectDelay(connectResult, exception);
            var eventArgs = new ConnectingFailedEventArgs(connectResult, exception, _failedConnectAttempts, _reconnectDelay);
            await RaiseAsync(ConnectingFailedEvent, _connectingFailedEvent, eventArgs, true).ConfigureAwait(false);
            return ReconnectionResult.NotConnected;
        }
    }

    /// <summary>Runs one maintenance step: connects, synchronizes subscriptions and controls the publisher.</summary>
    /// <param name="cancellationToken">Cancels the step.</param>
    /// <returns>A task that completes when the step ended.</returns>
    internal async Task TryMaintainConnectionAsync(CancellationToken cancellationToken)
    {
        await ReportConnectionStateAsync().ConfigureAwait(false);
        try
        {
            var connectionState = await ReconnectIfRequiredAsync(cancellationToken).ConfigureAwait(false);
            if (connectionState == ReconnectionResult.NotConnected)
            {
                await WaitForReconnectAsync(cancellationToken).ConfigureAwait(false);
            }
            else if (connectionState == ReconnectionResult.Reconnected)
            {
                await RestoreSubscriptionsAsync(cancellationToken).ConfigureAwait(false);
                StartPublishing();
            }
            else if (connectionState == ReconnectionResult.Recovered)
            {
                await PublishPendingSubscriptionsAsync(cancellationToken).ConfigureAwait(false);
                StartPublishing();
            }
            else
            {
                await SynchronizeAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            _logger.Error(exception, "Error exception while maintaining connection.");
        }

        await ReportConnectionStateAsync().ConfigureAwait(false);
    }

    /// <summary>Connects as soon as the underlying client has closed the previous connection.</summary>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The answer of the server.</returns>
    private async Task<MqttClientConnectResult> ConnectAsync(CancellationToken cancellationToken)
    {
        var connectionClosed = Volatile.Read(ref _connectionClosed);
        try
        {
            return await SendConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException) when (connectionClosed is not null)
        {
            // The underlying client accepts no attempt before the message handlers of the lost connection have returned.
            using var closingTimeout = NewTimeoutToken(cancellationToken);
            await connectionClosed.Task.WaitAsync(closingTimeout.Token).ConfigureAwait(false);
        }

        return await SendConnectAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sends one connection request.</summary>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The answer of the server.</returns>
    private async Task<MqttClientConnectResult> SendConnectAsync(CancellationToken cancellationToken)
    {
        var options = Options!;
        using var connectTimeout = NewTimeoutToken(cancellationToken);

        // Handlers of the underlying client run inside this call.
        using var scope = EnterCallback();
        try
        {
            var connecting = InternalClient.ConnectAsync(_redirects.GetClientOptions(options), connectTimeout.Token);
            scope.MarkAwaited();
            return await connecting.ConfigureAwait(false);
        }
        finally
        {
            _redirects.CompleteAttempt();
        }
    }

    /// <summary>Gets the delay before the next connection attempt.</summary>
    /// <param name="connectResult">The answer of the server, if any.</param>
    /// <param name="exception">The failure.</param>
    /// <returns>The delay, or <see langword="null"/> when no attempt follows.</returns>
    private TimeSpan? GetReconnectDelay(MqttClientConnectResult? connectResult, Exception exception)
    {
        var options = Options!;
        using var scope = EnterCallback();
        _failedConnectAttempts++;
        if (_redirects.TryApplyRefusal(connectResult, options) && _failedConnectAttempts == 1)
        {
            return TimeSpan.Zero;
        }

        if (options.ReconnectPolicy is not { } policy)
        {
            return options.AutoReconnectDelay;
        }

        try
        {
            var context = new MqttReconnectContext(_failedConnectAttempts, exception, connectResult?.ResultCode);
            return policy.AllowsRetry(context) ? policy.GetDelay(_failedConnectAttempts) : null;
        }
        catch (Exception policyException)
        {
            _logger.Error(policyException, "The reconnect policy failed.");
            return options.AutoReconnectDelay;
        }
    }

    /// <summary>Waits before the next connection attempt or ends the run.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task that completes when the next attempt is due.</returns>
    private async Task WaitForReconnectAsync(CancellationToken cancellationToken)
    {
        if (_reconnectDelay is { } delay)
        {
            await Task.Delay(TimerLimits.Limit(delay), Options!.TimeProvider, cancellationToken).ConfigureAwait(false);
            return;
        }

        _logger.Warning("The reconnect policy ended the connection attempts.");
        _hasGivenUp = true;
    }

    /// <summary>Sends pending subscription changes and restarts the publisher when it ended.</summary>
    /// <param name="cancellationToken">Cancels the synchronization.</param>
    /// <returns>A task that completes after the connection check interval.</returns>
    private async Task SynchronizeAsync(CancellationToken cancellationToken)
    {
        var options = Options!;
        var needsPublisher = _publisher is null or { IsCompleted: true };
        if (needsPublisher || IsSubscriptionRetryDue(options))
        {
            await PublishPendingSubscriptionsAsync(cancellationToken).ConfigureAwait(false);
        }

        if (needsPublisher)
        {
            StartPublishing();
        }

        await PublishSubscriptionsAsync(GetCheckInterval(options), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Raises the state notification when the connection state changed since the last report.</summary>
    /// <returns>A task that completes after the observers were notified.</returns>
    private async Task ReportConnectionStateAsync()
    {
        var isConnected = InternalClient.IsConnected;
        if (isConnected == _reportedConnectionState)
        {
            return;
        }

        _reportedConnectionState = isConnected;
        await RaiseAsync(ConnectionStateChangedEvent, _connectionStateChangedEvent, EventArgs.Empty, true).ConfigureAwait(false);
    }
}
