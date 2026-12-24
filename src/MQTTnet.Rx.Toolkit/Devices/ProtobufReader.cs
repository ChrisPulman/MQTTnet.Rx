// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Reads the fields of a protocol buffer message.</summary>
/// <param name="data">The message.</param>
internal ref struct ProtobufReader(ReadOnlySpan<byte> data)
{
    /// <summary>The number of bits that contain the type of a field.</summary>
    private const int TypeBits = 3;

    /// <summary>The number of value bits in a byte of a number.</summary>
    private const int NumberBits = 7;

    /// <summary>The number of bits of the longest number.</summary>
    private const int MaximumBits = 64;

    /// <summary>The bit that marks the last byte of a number when it is not set.</summary>
    private const int MoreFlag = 0x80;

    /// <summary>The bytes that have not been read.</summary>
    private ReadOnlySpan<byte> _rest = data;

    /// <summary>Gets the bytes of a text, a byte array or a nested message. Other fields have no bytes.</summary>
    internal ReadOnlySpan<byte> Bytes { get; private set; }

    /// <summary>Gets the number of the current field.</summary>
    internal ulong Field { get; private set; }

    /// <summary>Gets the bits of a number. Texts, byte arrays and nested messages have the number zero.</summary>
    internal ulong Number { get; private set; }

    /// <summary>Reads the next field.</summary>
    /// <returns><see langword="false"/> at the end of the message.</returns>
    /// <exception cref="FormatException">The message is damaged.</exception>
    internal bool Read()
    {
        if (_rest.IsEmpty)
        {
            return false;
        }

        const int fixed64 = 1;
        const int length = 2;
        const int fixed32 = 5;
        var tag = ReadNumber();
        Field = tag >> TypeBits;
        Number = 0;
        Bytes = default;
        switch ((int)(tag & ((1 << TypeBits) - 1)))
        {
            case 0:
            {
                Number = ReadNumber();
                break;
            }

            case fixed64:
            {
                Number = BinaryPrimitives.ReadUInt64LittleEndian(Take(sizeof(ulong)));
                break;
            }

            case length:
            {
                Bytes = Take(ReadNumber());
                break;
            }

            case fixed32:
            {
                Number = BinaryPrimitives.ReadUInt32LittleEndian(Take(sizeof(uint)));
                break;
            }

            default:
            {
                throw new FormatException("The payload contains an unknown field type.");
            }
        }

        return true;
    }

    /// <summary>Reads a number of variable length.</summary>
    /// <returns>The number.</returns>
    /// <exception cref="FormatException">The number is too long or not complete.</exception>
    private ulong ReadNumber()
    {
        ulong number = 0;
        for (var shift = 0; shift < MaximumBits; shift += NumberBits)
        {
            var part = Take(1)[0];
            number |= (ulong)(part & (MoreFlag - 1)) << shift;
            if (part < MoreFlag)
            {
                return number;
            }
        }

        throw new FormatException("The payload contains a number that is too long.");
    }

    /// <summary>Takes bytes from the start of the rest.</summary>
    /// <param name="count">The number of bytes.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="FormatException">The message is too short.</exception>
    private ReadOnlySpan<byte> Take(ulong count)
    {
        if (count > (ulong)_rest.Length)
        {
            throw new FormatException("The payload is not complete.");
        }

        var bytes = _rest[..(int)count];
        _rest = _rest[(int)count..];
        return bytes;
    }
}
