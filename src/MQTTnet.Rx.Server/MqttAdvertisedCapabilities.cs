// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Describes the limits that a broker tells its MQTT 5 clients when they connect.</summary>
/// <remarks>
/// A property without a value keeps what MQTTnet sends. Clients are expected to respect the limits, but MQTTnet does not
/// reject a client that ignores them.
/// </remarks>
[System.Diagnostics.DebuggerDisplay("MqttAdvertisedCapabilities: {ToString(),nq}")]
public sealed record MqttAdvertisedCapabilities
{
    /// <summary>Gets the keep-alive period in seconds that replaces the period of the client.</summary>
    /// <remarks>
    /// The broker still checks the period that the client asked for, so a greater value lets it disconnect idle clients.
    /// </remarks>
    public ushort? ServerKeepAlive { get; init; }

    /// <summary>Gets the number of unacknowledged messages that a client can send at the same time.</summary>
    public ushort? ReceiveMaximum { get; init; }

    /// <summary>Gets the size in bytes of the largest packet that a client can send.</summary>
    public uint? MaximumPacketSize { get; init; }

    /// <summary>Gets the highest quality of service with which a client can publish.</summary>
    public MqttQualityOfServiceLevel? MaximumQualityOfServiceLevel { get; init; }

    /// <summary>Gets the highest topic alias that a client can use.</summary>
    public ushort? TopicAliasMaximum { get; init; }

    /// <summary>Gets whether clients can publish retained messages.</summary>
    public bool? RetainAvailable { get; init; }

    /// <summary>Gets the text from which clients create their response topics.</summary>
    public string? ResponseInformation { get; init; }

    /// <summary>Writes the limits to a connection acknowledgement.</summary>
    /// <param name="packet">The connection acknowledgement.</param>
    internal void ApplyTo(MqttConnAckPacket packet)
    {
        packet.ServerKeepAlive = ServerKeepAlive ?? packet.ServerKeepAlive;
        packet.ReceiveMaximum = ReceiveMaximum ?? packet.ReceiveMaximum;
        packet.MaximumPacketSize = MaximumPacketSize ?? packet.MaximumPacketSize;
        packet.MaximumQoS = MaximumQualityOfServiceLevel ?? packet.MaximumQoS;
        packet.TopicAliasMaximum = TopicAliasMaximum ?? packet.TopicAliasMaximum;
        packet.RetainAvailable = RetainAvailable ?? packet.RetainAvailable;
        packet.ResponseInformation = ResponseInformation ?? packet.ResponseInformation;
    }
}
