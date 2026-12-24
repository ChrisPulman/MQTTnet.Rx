// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Contains the start, stop and disposal of the resilient MQTT client.</summary>
internal sealed partial class ResilientMqttClient
{
    /// <summary>Starts the resilient MQTT client.</summary>
    /// <param name="options">The options, which must contain client options.</param>
    /// <returns>A task that completes after the stored messages are loaded and the background run is started.</returns>
    /// <exception cref="ArgumentException">The options contain no client options.</exception>
    /// <exception cref="InvalidOperationException">The client is already started.</exception>
    /// <exception cref="OperationCanceledException">The client was stopped during the start.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StartAsync(ResilientMqttClientOptions options) => StartAsync(options, CancellationToken.None);

    /// <summary>Starts the resilient MQTT client.</summary>
    /// <param name="options">The options, which must contain client options.</param>
    /// <param name="cancellationToken">Cancels the start. A completed start is not affected.</param>
    /// <returns>A task that completes after the stored messages are loaded and the background run is started.</returns>
    /// <exception cref="ArgumentException">The options contain no client options.</exception>
    /// <exception cref="InvalidOperationException">The client is already started.</exception>
    /// <exception cref="OperationCanceledException">The start was canceled, or the client was stopped during the start.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    public async Task StartAsync(ResilientMqttClientOptions options, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(options);
        if (options.ClientOptions is null)
        {
            throw new ArgumentException("The client options are not set.", nameof(options));
        }

        var run = await AcquireRunAsync(cancellationToken).ConfigureAwait(false);
        List<ResilientMqttApplicationMessage> skippedMessages;
        try
        {
            using var startCancellation = CancellationTokenSource.CreateLinkedTokenSource(run.StopToken, cancellationToken);
            skippedMessages = await RestoreQueueAsync(options, startCancellation.Token).ConfigureAwait(false);
            BeginRun(run);
        }
        catch (Exception)
        {
            if (run.IsStopRequested)
            {
                _messageQueue.Replace([]);
            }

            run.Dispose();
            ThrowIfDisposed();
            throw;
        }

        _logger.Info("Started");
        RaisePendingCountChanged();
        await NotifySkippedAsync(skippedMessages, ApplicationMessageSkipReason.QueueFull).ConfigureAwait(false);
    }

    /// <summary>Stops the resilient MQTT client and clears its queue and subscriptions.</summary>
    /// <param name="cleanDisconnect">Whether the client sends a DISCONNECT packet and closes the connection.</param>
    /// <returns>A task that completes after the background work ended.</returns>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    /// <remarks>Inside a callback that the client waits for, the task completes when the stop is requested. The client
    /// then stops after the callback returned.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StopAsync(bool cleanDisconnect = true) => StopAsync(cleanDisconnect, CancellationToken.None);

    /// <summary>Stops the resilient MQTT client and clears its queue and subscriptions.</summary>
    /// <param name="cleanDisconnect">Whether the client sends a DISCONNECT packet and closes the connection.</param>
    /// <param name="cancellationToken">Cancels the wait. The client stops nevertheless.</param>
    /// <returns>A task that completes after the background work ended.</returns>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    /// <exception cref="OperationCanceledException">The wait was canceled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StopAsync(bool cleanDisconnect, CancellationToken cancellationToken) =>
        StopCoreAsync(cleanDisconnect ? new() : null, cancellationToken);

    /// <summary>Stops the client with a custom DISCONNECT packet and clears its queue and subscriptions.</summary>
    /// <param name="options">The reason, reason text and MQTT 5 properties of the DISCONNECT packet.</param>
    /// <param name="cancellationToken">Cancels the wait. The client stops nevertheless.</param>
    /// <returns>A task that completes after the background work ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    /// <exception cref="OperationCanceledException">The wait was canceled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StopAsync(MqttClientDisconnectOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        return StopCoreAsync(options, cancellationToken);
    }

    /// <summary>Gets the rest of a time limit.</summary>
    /// <param name="timeout">The time limit.</param>
    /// <param name="elapsed">The time that has passed.</param>
    /// <returns>The remaining duration, or zero when the time has passed.</returns>
    internal static TimeSpan GetRemainingTime(TimeSpan timeout, TimeSpan elapsed) => elapsed < timeout ? timeout - elapsed : TimeSpan.Zero;

    /// <summary>Stops the background work and releases the client.</summary>
    /// <param name="disposing"><c>true</c> to release managed resources; otherwise, <c>false</c>.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            var run = RequestStop(null);
            if (run is null or { IsCompleted: true })
            {
                ReleaseResources();
            }
            else if (_callback.Value is { IsActive: true })
            {
                // The run waits for the callback that disposes the client, so the release has to wait for the run.
                _ = ReleaseAfterRunAsync(run);
            }
            else
            {
                run.Completion.GetAwaiter().GetResult();
                ReleaseResources();
            }
        }

        base.Dispose(disposing);
    }

    /// <summary>Waits until a previous run ended and creates the next one.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The new run.</returns>
    /// <exception cref="InvalidOperationException">The client is started, or it stops only after the current callback returned.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    private async Task<BackgroundOperation> AcquireRunAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            BackgroundOperation previous;
            lock (_lifecycleLock)
            {
                ThrowIfDisposed();
                if (_run is null or { IsCompleted: true })
                {
                    _disconnectOptions = null;
                    _hasGivenUp = false;
                    return _run = new();
                }

                previous = _run;
            }

            if (!previous.IsStopRequested)
            {
                throw new InvalidOperationException("The managed client is already started.");
            }

            await WaitForAsync(previous, cancellationToken).ConfigureAwait(false);
            if (!previous.IsCompleted)
            {
                throw new InvalidOperationException("The managed client stops after the current callback returned. Start it again after that.");
            }
        }
    }

    /// <summary>Starts the background work of a run.</summary>
    /// <param name="run">The run.</param>
    /// <exception cref="OperationCanceledException">The run was stopped before it began.</exception>
    private void BeginRun(BackgroundOperation run)
    {
        lock (_lifecycleLock)
        {
            run.StopToken.ThrowIfCancellationRequested();
            _isStarted = true;
        }

        _ = Task.Run(() => ExecuteRunAsync(run), CancellationToken.None);
    }

    /// <summary>Keeps the connection until the stop, then closes it and ends the publisher.</summary>
    /// <param name="run">The run.</param>
    /// <returns>A task that completes when the run ended.</returns>
    private async Task ExecuteRunAsync(BackgroundOperation run)
    {
        // The run must not belong to the callback that started it.
        _callback.Value = null;
        _failedConnectAttempts = 0;
        _reportedConnectionState = InternalClient.IsConnected;
        _redirects.Begin(Options!);
        try
        {
            await MaintainConnectionAsync(run.StopToken).ConfigureAwait(false);
            await CloseConnectionAsync().ConfigureAwait(false);
            await StopPublishing().ConfigureAwait(false);
            if (run.IsStopRequested)
            {
                using var scope = EnterCallback();
                ClearState();
            }
        }
        finally
        {
            _redirects.End();
            _isStarted = false;
            run.Dispose();
        }
    }

    /// <summary>Sends the requested DISCONNECT packet and reports the closed connection.</summary>
    /// <returns>A task that completes after the observers were notified.</returns>
    private async Task CloseConnectionAsync()
    {
        try
        {
            if (Interlocked.Exchange(ref _disconnectOptions, null) is { } disconnectOptions)
            {
                using var disconnectTimeout = NewTimeoutToken(CancellationToken.None);

                // Handlers of the underlying client run inside this call.
                using var scope = EnterCallback();
                var disconnecting = InternalClient.DisconnectAsync(disconnectOptions, disconnectTimeout.Token);
                scope.MarkAwaited();
                await disconnecting.ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.Warning("Timeout while sending DISCONNECT packet.");
        }
        catch (Exception exception)
        {
            _logger.Error(exception, "Error while disconnecting.");
        }

        _logger.Info("Stopped");
        await ReportConnectionStateAsync().ConfigureAwait(false);
    }

    /// <summary>Requests the stop of the current run.</summary>
    /// <param name="disconnectOptions">The DISCONNECT packet, or <see langword="null"/> to send no other one than a packet
    /// that was requested before.</param>
    /// <returns>The run, or <see langword="null"/> when the client was never started.</returns>
    private BackgroundOperation? RequestStop(MqttClientDisconnectOptions? disconnectOptions)
    {
        BackgroundOperation? run;
        lock (_lifecycleLock)
        {
            run = _run;
            _disconnectOptions = disconnectOptions ?? _disconnectOptions;
            _isStarted = false;
            run?.RequestStop();
        }

        return run;
    }

    /// <summary>Stops the client and clears its queue and subscriptions.</summary>
    /// <param name="disconnectOptions">The DISCONNECT packet, or <see langword="null"/> to send none.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task that completes after the background work ended.</returns>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    private async Task StopCoreAsync(MqttClientDisconnectOptions? disconnectOptions, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        var run = RequestStop(disconnectOptions);
        if (run is { IsCompleted: false })
        {
            await WaitForAsync(run, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            if (run is not null && InternalClient.IsConnected)
            {
                // An earlier stop can have left the connection open.
                await CloseConnectionAsync().ConfigureAwait(false);
            }

            await StopPublishing().ConfigureAwait(false);
            _messageQueue.Replace([]);
            RaisePendingCountChanged();
        }

        if (!_hasGivenUp || run is { IsCompleted: false })
        {
            return;
        }

        _hasGivenUp = false;
        ClearState();
    }

    /// <summary>Waits until background work ended or, inside a callback, until that work waits for the callback.</summary>
    /// <param name="operation">The background work.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task that completes when the caller can continue.</returns>
    private Task WaitForAsync(BackgroundOperation operation, CancellationToken cancellationToken)
    {
        var completion = _callback.Value is { IsActive: true } callback
            ? Task.WhenAny(operation.Completion, callback.Awaited)
            : operation.Completion;
        return completion.WaitAsync(cancellationToken);
    }

    /// <summary>Releases the client after its run ended.</summary>
    /// <param name="run">The run.</param>
    /// <returns>A task that completes after the release.</returns>
    private async Task ReleaseAfterRunAsync(BackgroundOperation run)
    {
        await run.Completion.ConfigureAwait(false);
        ReleaseResources();
    }

    /// <summary>Releases the transport, the storage and the synchronization objects.</summary>
    private void ReleaseResources()
    {
        _ = StopPublishing();
        _messageQueue.Replace([]);
        _messageQueueLock.Dispose();
        InternalClient.ApplicationMessageReceivedAsync -= HandleApplicationMessageReceivedAsync;
        InternalClient.ConnectedAsync -= HandleConnectedAsync;
        InternalClient.DisconnectedAsync -= HandleDisconnectedAsync;
        InternalClient.Dispose();
        _subscriptions.Dispose();
        _run?.Dispose();
        _publisher?.Dispose();
        _storageManager?.Dispose();
    }
}
