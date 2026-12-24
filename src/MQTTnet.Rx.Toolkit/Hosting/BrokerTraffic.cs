// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Counts what the broker exchanged with its clients. Received means sent by a client.</summary>
/// <param name="BytesReceived">The received bytes.</param>
/// <param name="BytesSent">The sent bytes.</param>
/// <param name="PacketsReceived">The received control packets.</param>
/// <param name="PacketsSent">The sent control packets.</param>
/// <param name="MessagesReceived">The messages published by clients.</param>
/// <param name="MessagesSent">The messages delivered to clients.</param>
internal readonly record struct BrokerTraffic(
    long BytesReceived,
    long BytesSent,
    long PacketsReceived,
    long PacketsSent,
    long MessagesReceived,
    long MessagesSent)
{
    /// <summary>Adds the counts of two values.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns>The sums.</returns>
    public static BrokerTraffic operator +(BrokerTraffic left, BrokerTraffic right) => new(
        left.BytesReceived + right.BytesReceived,
        left.BytesSent + right.BytesSent,
        left.PacketsReceived + right.PacketsReceived,
        left.PacketsSent + right.PacketsSent,
        left.MessagesReceived + right.MessagesReceived,
        left.MessagesSent + right.MessagesSent);

    /// <summary>Reads the counts of one connection.</summary>
    /// <param name="client">The client.</param>
    /// <returns>The counts since the client connected.</returns>
    /// <remarks>MQTTnet counts from the view of the client, so the bytes that a client received are the bytes that the broker sent.</remarks>
    internal static BrokerTraffic Of(MqttClientStatus client) => new(
        client.BytesSent,
        client.BytesReceived,
        client.SentPacketsCount,
        client.ReceivedPacketsCount,
        client.SentApplicationMessagesCount,
        client.ReceivedApplicationMessagesCount);
}
