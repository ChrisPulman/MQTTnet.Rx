// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Removes expired sessions and expired retained messages from a broker.</summary>
internal sealed class ExpiryEnforcer : IServerTracker<MqttExpiryEvent>
{
    /// <summary>The time at which the retained message of a topic expires.</summary>
    private readonly ConcurrentDictionary<string, DateTimeOffset> _deadlines = new(StringComparer.Ordinal);

    /// <summary>Holds the removals that are not reported yet.</summary>
    private readonly Queue<MqttExpiryEvent> _removed = new();

    /// <summary>The observed broker.</summary>
    private readonly MqttServer _server;

    /// <summary>Provides the time.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Starts the scans.</summary>
    private readonly PeriodicTimer _timer;

    /// <summary>Tracks the first scan.</summary>
    private bool _scanned;

    /// <summary>Initializes a new instance of the <see cref="ExpiryEnforcer"/> class.</summary>
    /// <param name="server">The observed broker.</param>
    /// <param name="scanInterval">The time between two scans.</param>
    /// <param name="timeProvider">Provides the time and the timer.</param>
    internal ExpiryEnforcer(MqttServer server, TimeSpan scanInterval, TimeProvider timeProvider)
    {
        _server = server;
        _timer = new(scanInterval, timeProvider);
        _timeProvider = timeProvider;
        server.InterceptingPublishAsync += OnPublishAsync;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.InterceptingPublishAsync -= OnPublishAsync;
        _timer.Dispose();
    }

    /// <inheritdoc/>
    public async ValueTask<MqttExpiryEvent> ReadAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            if (_removed.TryDequeue(out var removed))
            {
                return removed;
            }

            if (_scanned)
            {
                _ = await _timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false);
            }

            _scanned = true;
            var now = _timeProvider.GetUtcNow();
            await DeleteSessionsAsync(now).ConfigureAwait(false);
            await ClearRetainedMessagesAsync(now).ConfigureAwait(false);
        }
    }

    /// <summary>Determines whether a session has expired.</summary>
    /// <param name="session">The session.</param>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when the client is away for longer than the expiry interval.</returns>
    /// <remarks>
    /// MQTTnet reports an interval of zero for sessions of MQTT 3.1.1 clients, which do not expire. The greatest value
    /// also means that a session does not expire.
    /// </remarks>
    private static bool IsExpired(MqttSessionStatus session, DateTimeOffset now) =>
        session.ExpiryInterval is > 0 and < uint.MaxValue
        && session.DisconnectedTimestamp is { } disconnected
        && now >= new DateTimeOffset(disconnected).AddSeconds(session.ExpiryInterval);

    /// <summary>Deletes every expired session.</summary>
    /// <param name="now">The current time.</param>
    /// <returns>A task that completes when the sessions are deleted.</returns>
    private async Task DeleteSessionsAsync(DateTimeOffset now)
    {
        foreach (var session in await BrokerStatusReader.ReadSessionsAsync(_server).ConfigureAwait(false))
        {
            if (!IsExpired(session, now))
            {
                continue;
            }

            await session.DeleteAsync().ConfigureAwait(false);
            _removed.Enqueue(new(MqttExpiryKind.Session, session.Id));
        }
    }

    /// <summary>Clears every expired retained message.</summary>
    /// <param name="now">The current time.</param>
    /// <returns>A task that completes when the messages are cleared.</returns>
    private async Task ClearRetainedMessagesAsync(DateTimeOffset now)
    {
        var retained = new HashSet<string>(StringComparer.Ordinal);
        foreach (var message in await BrokerStatusReader.ReadRetainedMessagesAsync(_server).ConfigureAwait(false))
        {
            _ = retained.Add(message.Topic);
            var deadline = _deadlines.GetOrAdd(message.Topic, GetDeadline(message));
            if (now >= deadline && await TryClearAsync(message.Topic).ConfigureAwait(false))
            {
                _removed.Enqueue(new(MqttExpiryKind.RetainedMessage, message.Topic));
            }
        }

        foreach (var (topic, _) in _deadlines)
        {
            if (!retained.Contains(topic))
            {
                _ = _deadlines.TryRemove(topic, out _);
            }
        }
    }

    /// <summary>Clears one retained message.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns><see langword="true"/> when the message was cleared, <see langword="false"/> when the broker stopped.</returns>
    private async Task<bool> TryClearAsync(string topic)
    {
        try
        {
            // The broker removes a retained message when it receives an empty payload.
            await _server.UpdateRetainedMessageAsync(new() { Topic = topic }).ConfigureAwait(false);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Records when a published message expires.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    /// <remarks>
    /// The broker reports no change when a message is published again with the same payload, although this restarts the
    /// expiry interval. The publish event covers this case.
    /// </remarks>
    private Task OnPublishAsync(InterceptingPublishEventArgs eventArgs)
    {
        var message = eventArgs.ApplicationMessage;
        if (message.Retain)
        {
            _deadlines[message.Topic] = GetDeadline(message);
        }

        return Task.CompletedTask;
    }

    /// <summary>Calculates when a message expires that arrives now.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The time of the expiry.</returns>
    private DateTimeOffset GetDeadline(MqttApplicationMessage message) => message.MessageExpiryInterval == 0
        ? DateTimeOffset.MaxValue
        : _timeProvider.GetUtcNow().AddSeconds(message.MessageExpiryInterval);
}
