// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Describes a client that is connected to the embedded broker. Received means sent by the client.</summary>
/// <param name="ClientId">The client identifier.</param>
/// <param name="UserName">The user name, or an empty string.</param>
/// <param name="Address">The network address and port of the client.</param>
/// <param name="Protocol">The MQTT version.</param>
/// <param name="ConnectedAt">The local time of the connection.</param>
/// <param name="LastPacketAt">The local time of the latest packet from the client.</param>
/// <param name="MessagesReceived">The messages published by the client.</param>
/// <param name="MessagesSent">The messages delivered to the client.</param>
/// <param name="BytesReceived">The bytes received from the client.</param>
/// <param name="BytesSent">The bytes sent to the client.</param>
internal sealed record BrokerClientInfo(
    string ClientId,
    string UserName,
    string Address,
    string Protocol,
    DateTimeOffset ConnectedAt,
    DateTimeOffset LastPacketAt,
    long MessagesReceived,
    long MessagesSent,
    long BytesReceived,
    long BytesSent);
