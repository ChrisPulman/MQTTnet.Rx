// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Adapter;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Decodes the packets of one MQTT connection. Callers must not decode packets concurrently.</summary>
/// <param name="options">The decoding options.</param>
internal sealed class MqttPacketDecoder(MqttPacketTraceOptions options)
{
    /// <summary>The number of flag bits below the packet type in the first byte.</summary>
    private const int PacketTypeShift = 4;

    /// <summary>The packet names from the MQTT specification, indexed by control packet type.</summary>
    private static readonly string[] PacketNames =
    [
        "RESERVED",
        "CONNECT",
        "CONNACK",
        "PUBLISH",
        "PUBACK",
        "PUBREC",
        "PUBREL",
        "PUBCOMP",
        "SUBSCRIBE",
        "SUBACK",
        "UNSUBSCRIBE",
        "UNSUBACK",
        "PINGREQ",
        "PINGRESP",
        "DISCONNECT",
        "AUTH",
    ];

    /// <summary>Reads the fixed header.</summary>
    private readonly MqttBufferReader _reader = new();

    /// <summary>Decodes packet bodies and remembers the protocol version of the connection.</summary>
    private readonly MqttPacketFormatterAdapter _formatter = new(options.ProtocolVersion, new(0, 0));

    /// <summary>Decodes one inspected packet.</summary>
    /// <param name="args">The inspected packet.</param>
    /// <returns>The packet trace. A decoding failure is part of the trace.</returns>
    internal MqttPacketTrace Decode(InspectMqttPacketEventArgs args)
    {
        var buffer = args.Buffer;
        var packetType = buffer.Length == 0 ? default : (MqttControlPacketType)(buffer[0] >> PacketTypeShift);
        MqttPacket? packet = null;
        Exception? decodeError = null;
        try
        {
            packet = Decode(buffer, packetType);
        }
        catch (Exception exception)
        {
            decodeError = exception;
        }

        var raw = new ReadOnlyMemory<byte>(buffer);
        if (options.RedactCredentials && CanCarryCredentials(packetType))
        {
            raw = default;
            MqttPacketCredentials.Redact(packet);
        }

        return new(
            options.TimeProvider.GetUtcNow(),
            args.Direction,
            packetType,
            PacketNames[(int)packetType],
            packet is MqttPacketWithIdentifier { PacketIdentifier: > 0 } identified ? identified.PacketIdentifier : null,
            buffer.Length,
            packet,
            raw,
            decodeError);
    }

    /// <summary>Determines whether packets of a type can carry credentials.</summary>
    /// <param name="packetType">The control packet type.</param>
    /// <returns><see langword="true"/> when the packet can carry credentials.</returns>
    private static bool CanCarryCredentials(MqttControlPacketType packetType) =>
        packetType is MqttControlPacketType.Connect or MqttControlPacketType.ConnAck or MqttControlPacketType.Auth;

    /// <summary>Decodes the packet bytes.</summary>
    /// <param name="buffer">The packet bytes, including the fixed header.</param>
    /// <param name="packetType">The control packet type.</param>
    /// <returns>The decoded packet.</returns>
    /// <exception cref="MqttProtocolViolationException">The bytes are not one complete MQTT packet.</exception>
    private MqttPacket Decode(byte[] buffer, MqttControlPacketType packetType)
    {
        _reader.SetBuffer(buffer, 0, buffer.Length);
        var fixedHeader = _reader.ReadByte();
        var remainingLength = _reader.ReadVariableByteInteger();
        if (remainingLength != _reader.BytesLeft)
        {
            throw new MqttProtocolViolationException(
                $"The fixed header announces {remainingLength} bytes but {_reader.BytesLeft} bytes follow.");
        }

        var received = new ReceivedMqttPacket(
            fixedHeader,
            new(buffer, _reader.Position, _reader.BytesLeft),
            buffer.Length);
        if (packetType == MqttControlPacketType.Connect)
        {
            _formatter.DetectProtocolVersion(received);
        }

        return _formatter.Decode(received);
    }
}
