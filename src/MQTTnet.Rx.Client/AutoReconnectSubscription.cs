// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives.Disposables;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Monitors every client of one subscription and reports each one after every connection.</summary>
internal sealed class AutoReconnectSubscription : IObserver<IMqttClient>, IDisposable
{
    /// <summary>The downstream observer.</summary>
    private readonly IObserver<IMqttClient> _observer;

    /// <summary>Controls when a client tries again.</summary>
    private readonly MqttReconnectPolicy _policy;

    /// <summary>The time source.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Serializes the notifications of different clients.</summary>
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Stops the recovery of every client.</summary>
    private readonly CancellationTokenSource _cancellation = new();

    /// <summary>The token of <see cref="_cancellation"/>, which stays usable after disposal.</summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>Owns the source subscription and the monitored clients.</summary>
    private readonly MultipleDisposable _resources = [];

    /// <summary>Whether the source emitted a client.</summary>
    private bool _hasClient;

    /// <summary>One after disposal.</summary>
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="AutoReconnectSubscription"/> class.</summary>
    /// <param name="observer">The downstream observer.</param>
    /// <param name="policy">Controls when a client tries again.</param>
    /// <param name="timeProvider">The time source.</param>
    internal AutoReconnectSubscription(
        IObserver<IMqttClient> observer,
        MqttReconnectPolicy policy,
        TimeProvider timeProvider)
    {
        _observer = observer;
        _policy = policy;
        _timeProvider = timeProvider;
        _cancellationToken = _cancellation.Token;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _cancellation.Cancel();
        _resources.Dispose();
        _cancellation.Dispose();
    }

    /// <inheritdoc/>
    public void OnNext(IMqttClient value)
    {
        _hasClient = true;
        var reconnector = new MqttClientReconnector(value, _policy, _timeProvider, ReportAsync, FailAsync, _cancellationToken);
        _resources.Add(reconnector);
        if (reconnector.Attach())
        {
            Report(value);
        }

        reconnector.Start();
    }

    /// <inheritdoc/>
    public void OnError(Exception error)
    {
        lock (_gate)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            _observer.OnError(error);
        }

        Dispose();
    }

    /// <inheritdoc/>
    public void OnCompleted()
    {
        // A completed source has no more clients, but the ones it emitted stay monitored.
        if (!_hasClient)
        {
            _observer.OnCompleted();
        }
    }

    /// <summary>Subscribes to the clients.</summary>
    /// <param name="clients">The clients to monitor.</param>
    /// <returns>This subscription.</returns>
    internal AutoReconnectSubscription Start(IObservable<IMqttClient> clients)
    {
        _resources.Add(clients.Subscribe(this));
        return this;
    }

    /// <summary>Emits a connected client.</summary>
    /// <param name="client">The client.</param>
    private void Report(IMqttClient client)
    {
        lock (_gate)
        {
            if (Volatile.Read(ref _disposed) == 0)
            {
                _observer.OnNext(client);
            }
        }
    }

    /// <summary>Emits a restored client.</summary>
    /// <param name="client">The client.</param>
    /// <param name="cancellationToken">The unused cancellation token.</param>
    /// <returns>A completed task.</returns>
    private ValueTask ReportAsync(IMqttClient client, CancellationToken cancellationToken)
    {
        Report(client);
        return ValueTask.CompletedTask;
    }

    /// <summary>Ends the sequence with the failure of one client.</summary>
    /// <param name="failure">The failure.</param>
    /// <param name="cancellationToken">The unused cancellation token.</param>
    /// <returns>A completed task.</returns>
    private ValueTask FailAsync(Exception failure, CancellationToken cancellationToken)
    {
        OnError(failure);
        return ValueTask.CompletedTask;
    }
}
