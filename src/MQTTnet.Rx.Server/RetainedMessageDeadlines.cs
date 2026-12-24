// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Internal;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Records when the retained messages of a broker expire.</summary>
/// <remarks>
/// Only messages that the broker accepted count. The broker reports no change when a message is published again with the
/// same content, although this restarts the expiry interval, so the delivery events are observed as well.
/// </remarks>
internal sealed class RetainedMessageDeadlines : IDisposable
{
    /// <summary>The known messages by topic.</summary>
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>The observed broker.</summary>
    private readonly MqttServer _server;

    /// <summary>Provides the time.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="RetainedMessageDeadlines"/> class.</summary>
    /// <param name="server">The observed broker.</param>
    /// <param name="timeProvider">Provides the time.</param>
    internal RetainedMessageDeadlines(MqttServer server, TimeProvider timeProvider)
    {
        _server = server;
        _timeProvider = timeProvider;
        server.RetainedMessageChangedAsync += OnChangedAsync;
        server.ApplicationMessageEnqueuedOrDroppedAsync += OnEnqueuedAsync;
        server.ApplicationMessageNotConsumedAsync += OnNotConsumedAsync;
    }

    /// <summary>Gets a copy of the known topics.</summary>
    internal ICollection<string> Topics => _entries.Keys;

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.RetainedMessageChangedAsync -= OnChangedAsync;
        _server.ApplicationMessageEnqueuedOrDroppedAsync -= OnEnqueuedAsync;
        _server.ApplicationMessageNotConsumedAsync -= OnNotConsumedAsync;
    }

    /// <summary>Gets the time at which a stored message expires.</summary>
    /// <param name="stored">The message that the broker stores.</param>
    /// <returns>The time of the expiry. The interval of an unknown message starts now.</returns>
    internal DateTimeOffset GetDeadline(MqttApplicationMessage stored) =>
        _entries.TryGetValue(stored.Topic, out var entry) && ReferenceEquals(entry.Stored, stored)
            ? entry.Deadline
            : Record(stored);

    /// <summary>Forgets a topic.</summary>
    /// <param name="topic">The topic.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Forget(string topic) => _ = _entries.TryRemove(topic, out _);

    /// <summary>Determines whether the broker treats two messages as the same retained message.</summary>
    /// <param name="stored">The stored message.</param>
    /// <param name="published">The published message.</param>
    /// <returns><see langword="true"/> when the published message does not replace the stored one.</returns>
    private static bool HasSameContent(MqttApplicationMessage stored, MqttApplicationMessage published) =>
        ReferenceEquals(stored, published)
        || (stored.QualityOfServiceLevel == published.QualityOfServiceLevel
            && MqttMemoryHelper.SequenceEqual(stored.Payload, published.Payload));

    /// <summary>Starts the interval of a changed message.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    private Task OnChangedAsync(RetainedMessageChangedEventArgs eventArgs)
    {
        _ = Record(eventArgs.ChangedRetainedMessage);
        return Task.CompletedTask;
    }

    /// <summary>Handles a message that a session received.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnEnqueuedAsync(ApplicationMessageEnqueuedEventArgs eventArgs) => RestartAsync(eventArgs.ApplicationMessage);

    /// <summary>Handles a message without a receiver.</summary>
    /// <param name="eventArgs">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnNotConsumedAsync(ApplicationMessageNotConsumedEventArgs eventArgs) =>
        RestartAsync(eventArgs.ApplicationMessage);

    /// <summary>Restarts the interval of a stored message that was published again.</summary>
    /// <param name="published">The published message.</param>
    /// <returns>A completed task.</returns>
    private Task RestartAsync(MqttApplicationMessage published)
    {
        if (published.Retain
            && _entries.TryGetValue(published.Topic, out var entry)
            && HasSameContent(entry.Stored, published))
        {
            _ = _entries.TryUpdate(published.Topic, new(entry.Stored, CalculateDeadline(published)), entry);
        }

        return Task.CompletedTask;
    }

    /// <summary>Records a stored message whose interval starts now.</summary>
    /// <param name="stored">The message.</param>
    /// <returns>The time of the expiry.</returns>
    private DateTimeOffset Record(MqttApplicationMessage stored)
    {
        var deadline = CalculateDeadline(stored);
        _entries[stored.Topic] = new(stored, deadline);
        return deadline;
    }

    /// <summary>Calculates when a message expires that arrives now.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The time of the expiry.</returns>
    private DateTimeOffset CalculateDeadline(MqttApplicationMessage message) => message.MessageExpiryInterval == 0
        ? DateTimeOffset.MaxValue
        : _timeProvider.GetUtcNow().AddSeconds(message.MessageExpiryInterval);

    /// <summary>Holds the expiry of one retained message.</summary>
    /// <param name="Stored">The message that the broker stores.</param>
    /// <param name="Deadline">The time of the expiry.</param>
    private sealed record Entry(MqttApplicationMessage Stored, DateTimeOffset Deadline);
}
