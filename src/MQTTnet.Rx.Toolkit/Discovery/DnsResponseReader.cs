// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Reads the records of a DNS response. Every length in the message is checked, because any device in the network can send one.</summary>
internal ref struct DnsResponseReader
{
    /// <summary>The bit that marks a response.</summary>
    private const int ResponseFlag = 0x8000;

    /// <summary>The first length byte that marks a pointer to an earlier name.</summary>
    private const int PointerMark = 0xC0;

    /// <summary>The longest label.</summary>
    private const int MaximumLabelLength = 63;

    /// <summary>The number of bytes for the type and the class of a question.</summary>
    private const int QuestionTail = 4;

    /// <summary>The number of bytes for the class and the lifetime of a record.</summary>
    private const int ClassAndLifetime = 6;

    /// <summary>The number of bytes for the priority and the weight of a service.</summary>
    private const int PriorityAndWeight = 4;

    /// <summary>Stores the message.</summary>
    private readonly ReadOnlySpan<byte> _message;

    /// <summary>Stores the position of the next byte.</summary>
    private int _position;

    /// <summary>Initializes a new instance of the <see cref="DnsResponseReader"/> struct.</summary>
    /// <param name="message">The message.</param>
    private DnsResponseReader(ReadOnlySpan<byte> message) => _message = message;

    /// <summary>Reads a message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The records with a known type, or an empty list for a query or a damaged message.</returns>
    internal static List<DnsRecord> Read(ReadOnlySpan<byte> message)
    {
        try
        {
            return new DnsResponseReader(message).ReadRecords();
        }
        catch (FormatException)
        {
            return [];
        }
    }

    /// <summary>Reads the header, skips the questions and reads the records.</summary>
    /// <returns>The records with a known type.</returns>
    /// <exception cref="FormatException">The message is damaged.</exception>
    private List<DnsRecord> ReadRecords()
    {
        List<DnsRecord> records = [];
        _ = ReadNumber();
        if ((ReadNumber() & ResponseFlag) == 0)
        {
            return records;
        }

        int questions = ReadNumber();
        var count = ReadNumber() + ReadNumber() + ReadNumber();
        for (var index = 0; index < questions; index++)
        {
            _ = ReadName();
            _ = Take(QuestionTail);
        }

        for (var index = 0; index < count; index++)
        {
            if (ReadRecord() is { } record)
            {
                records.Add(record);
            }
        }

        return records;
    }

    /// <summary>Reads one record.</summary>
    /// <returns>The record, or null for an unknown type.</returns>
    /// <exception cref="FormatException">The message is damaged.</exception>
    private DnsRecord? ReadRecord()
    {
        var name = ReadName();
        int type = ReadNumber();
        _ = Take(ClassAndLifetime);
        int length = ReadNumber();
        var end = _position + length;
        switch (type)
        {
            case DnsRecord.Pointer:
            {
                var target = ReadName();
                _position = end;
                return new(name, type, target, 0);
            }

            case DnsRecord.Service:
            {
                _ = Take(PriorityAndWeight);
                int port = ReadNumber();
                var target = ReadName();
                _position = end;
                return new(name, type, target, port);
            }

            case DnsRecord.Text:
            {
                return new(name, type, ReadText(end), 0);
            }

            case DnsRecord.Address when length == sizeof(uint):
            case DnsRecord.AddressV6 when length == sizeof(uint) * sizeof(uint):
            {
                return new(name, type, new IPAddress(Take(length)).ToString(), 0);
            }

            default:
            {
                _ = Take(length);
                return null;
            }
        }
    }

    /// <summary>Reads a name, which can continue at an earlier position.</summary>
    /// <returns>The labels separated by dots. A backslash protects a dot or a backslash inside a label.</returns>
    /// <exception cref="FormatException">The message is damaged.</exception>
    private string ReadName()
    {
        var name = new StringBuilder();
        var limit = _position;
        var end = -1;
        while (true)
        {
            int length = Take(1)[0];
            if (length == 0)
            {
                break;
            }

            if (length >= PointerMark)
            {
                var target = ((length - PointerMark) << 8) + Take(1)[0];
                end = end < 0 ? _position : end;

                // Each pointer must lead further back, so a loop is impossible.
                limit = target < limit ? target : throw new FormatException("The name contains a loop.");
                _position = target;
                continue;
            }

            _ = name.Append(name.Length == 0 ? string.Empty : ".").Append(ReadLabel(length));
        }

        _position = end < 0 ? _position : end;
        return name.ToString();
    }

    /// <summary>Reads a label.</summary>
    /// <param name="length">The number of bytes.</param>
    /// <returns>The label with a backslash before each dot and backslash.</returns>
    /// <exception cref="FormatException">The message is damaged.</exception>
    private string ReadLabel(int length) => length > MaximumLabelLength
        ? throw new FormatException("The label is too long.")
        : Encoding.UTF8.GetString(Take(length)).Replace("\\", "\\\\", StringComparison.Ordinal).Replace(".", "\\.", StringComparison.Ordinal);

    /// <summary>Reads a 16-bit number.</summary>
    /// <returns>The number.</returns>
    /// <exception cref="FormatException">The message is damaged.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort ReadNumber() => BinaryPrimitives.ReadUInt16BigEndian(Take(sizeof(ushort)));

    /// <summary>Reads the properties of a TXT record.</summary>
    /// <param name="end">The end of the record.</param>
    /// <returns>The properties separated by commas.</returns>
    /// <exception cref="FormatException">The message is damaged.</exception>
    private string ReadText(int end)
    {
        List<string> properties = [];
        while (_position < end)
        {
            var property = Encoding.UTF8.GetString(Take(Take(1)[0]));
            if (property.Length != 0)
            {
                properties.Add(property);
            }
        }

        return string.Join(", ", properties);
    }

    /// <summary>Reads bytes.</summary>
    /// <param name="count">The number of bytes.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="FormatException">The message ends earlier.</exception>
    private ReadOnlySpan<byte> Take(int count)
    {
        if (count > _message.Length - _position)
        {
            throw new FormatException("The message is incomplete.");
        }

        var bytes = _message.Slice(_position, count);
        _position += count;
        return bytes;
    }
}
