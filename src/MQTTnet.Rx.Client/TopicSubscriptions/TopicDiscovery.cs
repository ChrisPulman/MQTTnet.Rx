// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Disposables;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Tracks the topics of received messages for one observer.</summary>
/// <param name="observer">The observer that receives the active topics.</param>
/// <param name="expiry">The time after which a silent topic is removed.</param>
/// <param name="timeProvider">The clock that measures the time.</param>
internal sealed class TopicDiscovery(
    IObserver<IEnumerable<(string Topic, DateTime LastSeen)>> observer,
    TimeSpan expiry,
    TimeProvider timeProvider) : IObserver<MqttApplicationMessageReceivedEventArgs>, IDisposable
{
    /// <summary>The longest time between two removals of silent topics.</summary>
    private static readonly TimeSpan MaximumCleanupInterval = TimeSpan.FromMinutes(1);

    /// <summary>Guards the active topics and keeps the notifications in order.</summary>
    private readonly Lock _gate = new();

    /// <summary>Holds the message subscription and the timer.</summary>
    private readonly MultipleDisposable _resources = [];

    /// <summary>Stores the active topics, ordered by the time of their last message.</summary>
    private readonly List<(string Topic, DateTime LastSeen)> _topics = [];

    /// <summary>The number of topics in the most recent notification.</summary>
    private int _lastCount;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _resources.Dispose();

    /// <inheritdoc/>
    public void OnCompleted()
    {
        _resources.Dispose();
        observer.OnCompleted();
    }

    /// <inheritdoc/>
    public void OnError(Exception error)
    {
        _resources.Dispose();
        observer.OnError(error);
    }

    /// <summary>Records the topic of a message.</summary>
    /// <param name="value">The received message.</param>
    public void OnNext(MqttApplicationMessageReceivedEventArgs value)
    {
        var topic = value.ApplicationMessage.Topic;
        lock (_gate)
        {
            var index = _topics.FindIndex(entry => string.Equals(entry.Topic, topic, StringComparison.Ordinal));
            if (index >= 0)
            {
                _topics.RemoveAt(index);
            }

            _topics.Add((topic, timeProvider.GetUtcNow().UtcDateTime));
            if (_topics.Count != _lastCount)
            {
                Publish();
            }
        }
    }

    /// <summary>Starts to track topics.</summary>
    /// <param name="messages">The received messages.</param>
    internal void Start(IObservable<MqttApplicationMessageReceivedEventArgs> messages)
    {
        var interval = expiry < MaximumCleanupInterval ? expiry : MaximumCleanupInterval;
        _resources.Add(timeProvider.CreateTimer(static state => ((TopicDiscovery)state!).OnCleanup(), this, interval, interval));
        _resources.Add(messages.Subscribe(this));
    }

    /// <summary>Reports the active topics after the cleanup interval.</summary>
    private void OnCleanup()
    {
        lock (_gate)
        {
            Publish();
        }
    }

    /// <summary>Removes silent topics and sends a copy of the active ones. The caller holds the lock.</summary>
    private void Publish()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        _ = _topics.RemoveAll(entry => now - entry.LastSeen > expiry);
        _lastCount = _topics.Count;
        observer.OnNext(_topics.ToArray());
    }
}
