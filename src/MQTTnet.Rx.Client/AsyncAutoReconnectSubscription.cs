// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;
using ReactiveUI.Primitives.Async.Disposables;
using ReactiveUI.Primitives.Disposables;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Monitors every client of one asynchronous subscription and reports each one after every connection.</summary>
internal sealed class AsyncAutoReconnectSubscription : IAsyncDisposable
{
    /// <summary>The downstream observer.</summary>
    private readonly IObserverAsync<IMqttClient> _observer;

    /// <summary>Controls when a client tries again.</summary>
    private readonly MqttReconnectPolicy _policy;

    /// <summary>The time source.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Guards the order of the notifications.</summary>
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Owns the monitored clients.</summary>
    private readonly MultipleDisposable _reconnectors = [];

    /// <summary>Stops the recovery of every client.</summary>
    private readonly CancellationTokenSource _cancellation;

    /// <summary>The token of <see cref="_cancellation"/>, which stays usable after disposal.</summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>The last notification, which the next one waits for.</summary>
    private Task _lastNotification = Task.CompletedTask;

    /// <summary>Owns the source subscription.</summary>
    private IAsyncDisposable? _source;

    /// <summary>Whether the source emitted a client.</summary>
    private bool _hasClient;

    /// <summary>One after disposal.</summary>
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="AsyncAutoReconnectSubscription"/> class.</summary>
    /// <param name="observer">The downstream observer.</param>
    /// <param name="policy">Controls when a client tries again.</param>
    /// <param name="timeProvider">The time source.</param>
    /// <param name="cancellationToken">Ends the subscription.</param>
    internal AsyncAutoReconnectSubscription(
        IObserverAsync<IMqttClient> observer,
        MqttReconnectPolicy policy,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        _observer = observer;
        _policy = policy;
        _timeProvider = timeProvider;
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _cancellationToken = _cancellation.Token;
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await _cancellation.CancelAsync().ConfigureAwait(false);
        _reconnectors.Dispose();
        if (_source is not null)
        {
            await _source.DisposeAsync().ConfigureAwait(false);
        }

        _cancellation.Dispose();
    }

    /// <summary>Subscribes to the clients.</summary>
    /// <param name="clients">The clients to monitor.</param>
    /// <returns>This subscription.</returns>
    internal async ValueTask<IAsyncDisposable> StartAsync(IObservableAsync<IMqttClient> clients)
    {
        _source = await clients
            .SubscribeAsync(MonitorAsync, FailAsync, CompleteAsync, _cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Monitors a client and reports it when it is connected.</summary>
    /// <param name="client">The client.</param>
    /// <param name="cancellationToken">Cancels the notification.</param>
    /// <returns>A task that completes when a connected client was reported.</returns>
    private async ValueTask MonitorAsync(IMqttClient client, CancellationToken cancellationToken)
    {
        _hasClient = true;
        var reconnector = new MqttClientReconnector(client, _policy, _timeProvider, ReportAsync, FailAsync, _cancellationToken);
        _reconnectors.Add(reconnector);
        if (reconnector.Attach())
        {
            await ReportAsync(client, cancellationToken).ConfigureAwait(false);
        }

        reconnector.Start();
    }

    /// <summary>Forwards the end of the source unless clients are monitored.</summary>
    /// <param name="result">The result of the source.</param>
    /// <returns>A task that completes when the notification was delivered.</returns>
    private ValueTask CompleteAsync(Result result) =>
        _hasClient && result.IsSuccess
            ? ValueTask.CompletedTask
            : NotifyAsync(() => _observer.OnCompletedAsync(result));

    /// <summary>Emits a connected client.</summary>
    /// <param name="client">The client.</param>
    /// <param name="cancellationToken">Cancels the notification.</param>
    /// <returns>A task that completes when the notification was delivered.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ValueTask ReportAsync(IMqttClient client, CancellationToken cancellationToken) =>
        NotifyAsync(() => _observer.OnNextAsync(client, cancellationToken));

    /// <summary>Emits the failure of one client or of the source.</summary>
    /// <param name="failure">The failure.</param>
    /// <param name="cancellationToken">Cancels the notification.</param>
    /// <returns>A task that completes when the notification was delivered.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ValueTask FailAsync(Exception failure, CancellationToken cancellationToken) =>
        NotifyAsync(() => _observer.OnErrorResumeAsync(failure, cancellationToken));

    /// <summary>Delivers one notification after the previous one ended.</summary>
    /// <param name="notification">Notifies the observer.</param>
    /// <returns>A task that completes when the notification was delivered.</returns>
    private async ValueTask NotifyAsync(Func<ValueTask> notification)
    {
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task previous;
        lock (_gate)
        {
            previous = _lastNotification;
            _lastNotification = delivered.Task;
        }

        await previous.ConfigureAwait(false);
        try
        {
            await notification().ConfigureAwait(false);
        }
        finally
        {
            delivered.SetResult();
        }
    }
}
