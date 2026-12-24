// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Reports the number of pending messages to one observer.</summary>
internal sealed class PendingMessageCountSubscription : IDisposable
{
    /// <summary>Keeps the notifications in order.</summary>
    private readonly Lock _gate = new();

    /// <summary>The resilient client.</summary>
    private readonly IResilientMqttClient _client;

    /// <summary>The observer.</summary>
    private readonly IObserver<int> _observer;

    /// <summary>The last reported count.</summary>
    private int? _lastCount;

    /// <summary>Initializes a new instance of the <see cref="PendingMessageCountSubscription"/> class and reports the current count.</summary>
    /// <param name="client">The resilient client.</param>
    /// <param name="observer">The observer.</param>
    internal PendingMessageCountSubscription(IResilientMqttClient client, IObserver<int> observer)
    {
        _client = client;
        _observer = observer;
        client.PendingApplicationMessagesCountChangedEvent += HandleChange;
        client.ApplicationMessageProcessedEvent += HandleChange;
        client.ApplicationMessageSkippedEvent += HandleChange;
        HandleChange(client, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.PendingApplicationMessagesCountChangedEvent -= HandleChange;
        _client.ApplicationMessageProcessedEvent -= HandleChange;
        _client.ApplicationMessageSkippedEvent -= HandleChange;
    }

    /// <summary>Reports the current count when it differs from the last reported one.</summary>
    /// <param name="sender">The event source.</param>
    /// <param name="args">The event arguments.</param>
    private void HandleChange(object? sender, EventArgs args)
    {
        lock (_gate)
        {
            var count = _client.PendingApplicationMessagesCount;
            if (count == _lastCount)
            {
                return;
            }

            _lastCount = count;
            _observer.OnNext(count);
        }
    }
}
