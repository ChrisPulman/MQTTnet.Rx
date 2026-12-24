// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.Primitives.Signals;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Collects everything a session observes and delivers it to any number of observers, one notification at a time.</summary>
internal sealed class SessionOutputs : IDisposable
{
    /// <summary>Supplies the timestamps.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Stores the selected level, which MQTTnet reads on its own threads.</summary>
    private volatile LibraryLogLevel _libraryLogLevel = LibraryLogLevel.Warning;

    /// <summary>Initializes a new instance of the <see cref="SessionOutputs"/> class.</summary>
    /// <param name="timeProvider">The clock used for timestamps.</param>
    internal SessionOutputs(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        Connection = new(new BehaviorSignal<ConnectionEvent>(new(Now, ConnectionState.Disconnected, "NotConnected", null, 0)));
    }

    /// <summary>Gets the decoded packets of the embedded broker.</summary>
    internal SerializedSignal<BrokerPacket> BrokerPackets { get; } = new();

    /// <summary>Gets the raw packets of the client.</summary>
    internal SerializedSignal<ClientPacket> ClientPackets { get; } = new();

    /// <summary>Gets the connection changes, starting with the latest one.</summary>
    internal SerializedSignal<ConnectionEvent> Connection { get; }

    /// <summary>Gets or sets the least important MQTTnet message that is written to the log.</summary>
    internal LibraryLogLevel LibraryLogLevel
    {
        get => _libraryLogLevel;
        set => _libraryLogLevel = value;
    }

    /// <summary>Gets the log entries.</summary>
    internal SerializedSignal<MqttLogEntry> Log { get; } = new();

    /// <summary>Gets the application messages.</summary>
    internal SerializedSignal<ObservedMessage> Messages { get; } = new();

    /// <summary>Gets the clock used for timestamps.</summary>
    internal TimeProvider TimeProvider => _timeProvider;

    /// <summary>Gets the current local time.</summary>
    internal DateTimeOffset Now => _timeProvider.GetLocalNow();

    /// <inheritdoc/>
    public void Dispose()
    {
        End(Messages);
        End(ClientPackets);
        End(BrokerPackets);
        End(Connection);
        End(Log);
    }

    /// <summary>Publishes a connection change.</summary>
    /// <param name="state">The new state.</param>
    /// <param name="reason">The reason code name.</param>
    /// <param name="reasonString">The broker's explanation.</param>
    /// <param name="attempt">The automatic reconnect attempt, or zero.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void ReportConnection(ConnectionState state, string reason, string? reasonString, int attempt) =>
        Connection.OnNext(new(Now, state, reason, reasonString, attempt));

    /// <summary>Publishes a message.</summary>
    /// <param name="message">The observed message.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void ReportMessage(ObservedMessage message) => Messages.OnNext(message);

    /// <summary>Copies an MQTTnet message, because MQTTnet can reuse its buffers after the event.</summary>
    /// <param name="message">The MQTTnet message.</param>
    /// <param name="source">The source shown to the user.</param>
    /// <returns>The message snapshot.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ReceivedMqttMessage Snapshot(MqttApplicationMessage message, string source) =>
        message.ToReceivedMqttMessage(source, _timeProvider);

    /// <summary>Writes a log entry.</summary>
    /// <param name="level">The importance of the entry.</param>
    /// <param name="source">The component that creates the entry.</param>
    /// <param name="message">The entry text.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Write(ToolkitLogLevel level, string source, string message) =>
        Log.OnNext(new(Now, level, source, message));

    /// <summary>Writes a log entry with exception details.</summary>
    /// <param name="level">The importance of the entry.</param>
    /// <param name="source">The component that creates the entry.</param>
    /// <param name="message">The entry text.</param>
    /// <param name="exception">The failure to describe.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Write(ToolkitLogLevel level, string source, string message, Exception exception) =>
        Log.OnNext(new(Now, level, source, message) { Detail = exception.ToString() });

    /// <summary>Completes a sequence and releases its subscribers.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="signal">The sequence.</param>
    private static void End<T>(SerializedSignal<T> signal)
    {
        signal.OnCompleted();
        signal.Dispose();
    }
}
