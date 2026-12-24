// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Removes expired sessions and expired retained messages from a broker.</summary>
internal sealed class ExpiryEnforcer : IServerTracker<MqttExpiryEvent>
{
    /// <summary>Records when the retained messages expire.</summary>
    private readonly RetainedMessageDeadlines _deadlines;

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
        _deadlines = new(server, timeProvider);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _deadlines.Dispose();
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
    /// <remarks>
    /// The broker deletes sessions by client identifier, so an outdated list could delete the new session of a client that
    /// returned. The sessions are read again after every deletion that had to wait.
    /// </remarks>
    private async Task DeleteSessionsAsync(DateTimeOffset now)
    {
        var isOutdated = true;
        while (isOutdated)
        {
            isOutdated = await DeleteUntilOutdatedAsync(
                await BrokerStatusReader.ReadSessionsAsync(_server).ConfigureAwait(false),
                now).ConfigureAwait(false);
        }
    }

    /// <summary>Deletes expired sessions until a deletion has to wait.</summary>
    /// <param name="sessions">The sessions of the broker.</param>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when the list is outdated and can hold more expired sessions.</returns>
    private async Task<bool> DeleteUntilOutdatedAsync(IList<MqttSessionStatus> sessions, DateTimeOffset now)
    {
        foreach (var session in sessions)
        {
            if (!IsExpired(session, now))
            {
                continue;
            }

            var deletion = session.DeleteAsync();
            var isOutdated = !deletion.IsCompleted;
            await deletion.ConfigureAwait(false);
            _removed.Enqueue(new(MqttExpiryKind.Session, session.Id));
            if (isOutdated)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Clears every expired retained message.</summary>
    /// <param name="now">The current time.</param>
    /// <returns>A task that completes when the messages are cleared.</returns>
    private async Task ClearRetainedMessagesAsync(DateTimeOffset now)
    {
        var known = _deadlines.Topics;
        var retained = new HashSet<string>(StringComparer.Ordinal);
        foreach (var message in await BrokerStatusReader.ReadRetainedMessagesAsync(_server).ConfigureAwait(false))
        {
            _ = retained.Add(message.Topic);
            if (await TryClearAsync(message.Topic, now).ConfigureAwait(false))
            {
                _removed.Enqueue(new(MqttExpiryKind.RetainedMessage, message.Topic));
            }
        }

        foreach (var topic in known)
        {
            if (!retained.Contains(topic))
            {
                _deadlines.Forget(topic);
            }
        }
    }

    /// <summary>Clears one retained message when it is expired.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when the message was cleared, <see langword="false"/> when it is kept or the broker stopped.</returns>
    private async Task<bool> TryClearAsync(string topic, DateTimeOffset now)
    {
        try
        {
            // The message can change while the scan waits for the removal of another one.
            if (await _server.GetRetainedMessageAsync(topic).ConfigureAwait(false) is not { } message
                || now < _deadlines.GetDeadline(message))
            {
                return false;
            }

            // The broker removes a retained message when it receives an empty payload.
            await _server.UpdateRetainedMessageAsync(new() { Topic = topic }).ConfigureAwait(false);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
