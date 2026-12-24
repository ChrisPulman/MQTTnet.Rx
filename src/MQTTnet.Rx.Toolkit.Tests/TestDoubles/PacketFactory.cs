// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Creates observed packets.</summary>
internal static class PacketFactory
{
    /// <summary>The client identifier of broker packets.</summary>
    internal const string ClientId = "sensor-1";

    /// <summary>The initial size of the encoding buffer.</summary>
    private const int BufferSize = 256;

    /// <summary>Encodes a packet of the client.</summary>
    /// <param name="timestamp">The time of the observation.</param>
    /// <param name="direction">The direction seen from the client.</param>
    /// <param name="version">The protocol version.</param>
    /// <param name="packet">The packet.</param>
    /// <returns>The observed packet.</returns>
    internal static ClientPacket Encode(DateTimeOffset timestamp, MqttPacketFlowDirection direction, MqttProtocolVersion version, MqttPacket packet)
    {
        var formatter = new MqttPacketFormatterAdapter(version, new(BufferSize, BufferSize));
        return new(timestamp, direction, version, formatter.Encode(packet).ToArray());
    }

    /// <summary>Creates a message packet.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="qualityOfService">The quality of service.</param>
    /// <param name="identifier">The packet identifier.</param>
    /// <returns>The packet.</returns>
    internal static MqttPublishPacket CreatePublish(string topic, MqttQualityOfServiceLevel qualityOfService, ushort identifier) =>
        new() { Topic = topic, QualityOfServiceLevel = qualityOfService, PacketIdentifier = identifier };
}
