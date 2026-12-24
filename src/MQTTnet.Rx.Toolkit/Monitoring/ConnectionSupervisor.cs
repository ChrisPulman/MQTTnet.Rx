// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Reports the loss of a connection and restores it as long as its reconnect policy allows.</summary>
internal sealed class ConnectionSupervisor : IAsyncDisposable
{
    /// <summary>Receives connection changes and log entries.</summary>
    private readonly SessionOutputs _outputs;

    /// <summary>Lists the subscriptions that end with the connection.</summary>
    private readonly SubscriptionRegistry _registry;

    /// <summary>Tries to restore the connection and returns the failure, or null after success.</summary>
    private readonly Func<int, CancellationToken, Task<MqttReconnectContext?>> _reopen;

    /// <summary>Supplies the delay timers.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Stores the running supervision.</summary>
    private readonly Task _run;

    /// <summary>Ends the supervision, including a running reconnect attempt.</summary>
    private readonly CancellationTokenSource _stop = new();

    /// <summary>Initializes a new instance of the <see cref="ConnectionSupervisor"/> class and starts supervision.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="registry">The subscriptions of the session.</param>
    /// <param name="outputs">The outputs of the session.</param>
    /// <param name="timeProvider">The clock used for delays.</param>
    /// <param name="reopen">Tries to restore the connection. It receives the attempt number and returns the failure, or null after success.</param>
    internal ConnectionSupervisor(
        ClientConnection connection,
        SubscriptionRegistry registry,
        SessionOutputs outputs,
        TimeProvider timeProvider,
        Func<int, CancellationToken, Task<MqttReconnectContext?>> reopen)
    {
        Connection = connection;
        _registry = registry;
        _outputs = outputs;
        _timeProvider = timeProvider;
        _reopen = reopen;
        _run = RunAsync(_stop.Token);
    }

    /// <summary>Gets the supervised connection.</summary>
    internal ClientConnection Connection { get; }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _run.ConfigureAwait(false);
        _stop.Dispose();
    }

    /// <summary>Waits for connection losses until the connection cannot be restored.</summary>
    /// <param name="cancellationToken">Ends the supervision.</param>
    /// <returns>The running supervision.</returns>
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            MqttClientDisconnectedEventArgs loss;
            do
            {
                loss = await Connection.Ended.WaitAsync(cancellationToken).ConfigureAwait(false);
                ReportLoss(loss);
            }
            while (await RestoreAsync(loss, cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            // The session closes the connection.
        }
    }

    /// <summary>Suspends the subscriptions and publishes a connection loss.</summary>
    /// <param name="loss">The reason why the connection ended.</param>
    private void ReportLoss(MqttClientDisconnectedEventArgs loss)
    {
        _registry.ChangeState(SubscriptionState.Active, SubscriptionState.Suspended);
        _outputs.Connection.OnNext(new(_outputs.Now, ConnectionState.Disconnected, loss.Reason.ToString(), loss.ReasonString, 0) { Error = loss.Exception });
        var reason = MqttReasonDescriber.Describe(loss.Reason, loss.ReasonString, loss.UserProperties);
        if (loss.Exception is { } exception)
        {
            _outputs.Write(ToolkitLogLevel.Warning, ClientConnection.LogSource, $"Disconnected: {reason}; {exception.Message}", exception);
        }
        else
        {
            _outputs.Write(ToolkitLogLevel.Warning, ClientConnection.LogSource, $"Disconnected: {reason}.");
        }
    }

    /// <summary>Repeats the connection until the broker accepts it or the policy ends the attempts.</summary>
    /// <param name="loss">The reason why the connection ended.</param>
    /// <param name="cancellationToken">Cancels waiting and connecting.</param>
    /// <returns><see langword="true"/> when the connection was restored.</returns>
    private async Task<bool> RestoreAsync(MqttClientDisconnectedEventArgs loss, CancellationToken cancellationToken)
    {
        if (Connection.ReconnectPolicy is not { } policy)
        {
            return false;
        }

        if (loss.Reason == MqttClientDisconnectReason.SessionTakenOver)
        {
            _outputs.Write(ToolkitLogLevel.Warning, ClientConnection.LogSource, "Automatic reconnect stopped, because another client uses the same client identifier.");
            return false;
        }

        var failure = new MqttReconnectContext(0, loss.Exception, null);
        while (policy.AllowsRetry(failure))
        {
            var attempt = failure.Attempt + 1;
            var delay = policy.GetDelay(attempt);
            _outputs.Connection.OnNext(new(_outputs.Now, ConnectionState.Reconnecting, "RetryScheduled", null, attempt) { RetryDelay = delay });
            await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
            var result = await _reopen(attempt, cancellationToken).ConfigureAwait(false);
            if (result is null)
            {
                return true;
            }

            failure = result;
        }

        _outputs.Write(ToolkitLogLevel.Error, ClientConnection.LogSource, $"Automatic reconnect stopped after {failure.Attempt} attempts.");
        _outputs.ReportConnection(ConnectionState.Disconnected, "ReconnectStopped", null, failure.Attempt);
        return false;
    }
}
