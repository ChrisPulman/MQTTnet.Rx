// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter.V5;
using MQTTnet.Packets;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Reads redirects from MQTT 5 reason codes and packets.</summary>
internal static class ServerRedirectReader
{
    /// <summary>The first byte of a DISCONNECT packet.</summary>
    private const byte DisconnectHeader = (byte)MqttControlPacketType.Disconnect << 4;

    /// <summary>The bit that marks a length byte that is followed by another one.</summary>
    private const byte LengthContinuationFlag = 0x80;

    /// <summary>The size of a DISCONNECT packet without a reason.</summary>
    private const int EmptyPacketLength = 2;

    /// <summary>Reads the redirect of a reason code.</summary>
    /// <param name="reasonCode">The reason code. Its redirect values are the same in every packet type.</param>
    /// <param name="serverReference">The other server.</param>
    /// <param name="redirect">Receives the redirect.</param>
    /// <returns><see langword="true"/> when the server asked for another server.</returns>
    internal static bool TryRead(int reasonCode, string? serverReference, [NotNullWhen(true)] out MqttServerRedirect? redirect)
    {
        var reference = string.IsNullOrEmpty(serverReference) ? null : serverReference;
        redirect = reasonCode switch
        {
            (int)MqttDisconnectReasonCode.UseAnotherServer => new(reference, false),
            (int)MqttDisconnectReasonCode.ServerMoved => new(reference, true),
            _ => null,
        };
        return redirect is not null;
    }

    /// <summary>Reads the redirect of a received DISCONNECT packet.</summary>
    /// <param name="args">The inspected packet.</param>
    /// <param name="redirect">Receives the redirect.</param>
    /// <returns><see langword="true"/> when the server asked for another server.</returns>
    internal static bool TryRead(InspectMqttPacketEventArgs args, [NotNullWhen(true)] out MqttServerRedirect? redirect)
    {
        redirect = null;
        var packet = args.Buffer;
        if (args.Direction != MqttPacketFlowDirection.Inbound || packet.Length <= EmptyPacketLength || packet[0] != DisconnectHeader)
        {
            return false;
        }

        var bodyOffset = 1;
        while ((packet[bodyOffset] & LengthContinuationFlag) != 0)
        {
            bodyOffset++;
        }

        bodyOffset++;
        var body = new ArraySegment<byte>(packet, bodyOffset, packet.Length - bodyOffset);
        var disconnectPacket = (MqttDisconnectPacket)new MqttV5PacketDecoder().Decode(new(DisconnectHeader, body, packet.Length));
        return TryRead((int)disconnectPacket.ReasonCode, disconnectPacket.ServerReference, out redirect);
    }
}
