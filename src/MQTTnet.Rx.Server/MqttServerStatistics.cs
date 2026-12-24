// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Represents the load of a broker at one point in time.</summary>
/// <param name="IsStarted">Whether the broker accepts connections.</param>
/// <param name="ClientCount">The number of connected clients.</param>
/// <param name="SessionCount">The number of sessions, including the sessions of disconnected clients.</param>
/// <param name="RetainedMessageCount">The number of retained messages.</param>
/// <param name="BytesReceived">The bytes that the connected clients sent to the broker.</param>
/// <param name="BytesSent">The bytes that the broker sent to the connected clients.</param>
/// <param name="ReceivedPacketsCount">The packets that the connected clients sent to the broker.</param>
/// <param name="SentPacketsCount">The packets that the broker sent to the connected clients.</param>
/// <param name="ReceivedApplicationMessagesCount">The messages that the connected clients published.</param>
/// <param name="SentApplicationMessagesCount">The messages that the broker delivered to the connected clients.</param>
/// <param name="PendingApplicationMessagesCount">The messages that wait for delivery in all sessions.</param>
/// <remarks>
/// Received counts are what the broker received, and sent counts are what the broker sent. They belong to the current
/// connections, so they decrease when a client disconnects.
/// </remarks>
[System.Diagnostics.DebuggerDisplay("MqttServerStatistics: {ToString(),nq}")]
public sealed record MqttServerStatistics(
    bool IsStarted,
    int ClientCount,
    int SessionCount,
    int RetainedMessageCount,
    long BytesReceived,
    long BytesSent,
    long ReceivedPacketsCount,
    long SentPacketsCount,
    long ReceivedApplicationMessagesCount,
    long SentApplicationMessagesCount,
    long PendingApplicationMessagesCount);
