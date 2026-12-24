// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Text;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Builds a DNS query.</summary>
internal sealed class DnsQuery
{
    /// <summary>The size of the message header.</summary>
    private const int HeaderSize = 12;

    /// <summary>The position of the number of questions.</summary>
    private const int CountOffset = 4;

    /// <summary>The Internet class.</summary>
    private const ushort InternetClass = 1;

    /// <summary>The character that protects the next one.</summary>
    private const int Protection = '\\';

    /// <summary>The character between two labels.</summary>
    private const int Separator = '.';

    /// <summary>Stores the message.</summary>
    private readonly List<byte> _message = [.. new byte[HeaderSize]];

    /// <summary>Gets the number of questions.</summary>
    internal ushort Count { get; private set; }

    /// <summary>Adds a question.</summary>
    /// <param name="name">The name. A backslash protects a dot inside a label.</param>
    /// <param name="type">The record type.</param>
    internal void Add(string name, int type)
    {
        var label = new List<byte>();
        var isProtected = false;
        foreach (var rune in name.EnumerateRunes())
        {
            var character = isProtected ? default : rune;
            isProtected = character.Value == Protection;
            if (character.Value == Separator)
            {
                AddLabel(label);
            }
            else if (!isProtected)
            {
                label.AddRange(Encoding.UTF8.GetBytes(rune.ToString()));
            }
        }

        AddLabel(label);
        _message.Add(0);
        AddNumber((ushort)type);
        AddNumber(InternetClass);
        Count++;
    }

    /// <summary>Gets the message.</summary>
    /// <returns>The bytes to send.</returns>
    internal byte[] ToArray()
    {
        var message = _message.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(message.AsSpan(CountOffset), Count);
        return message;
    }

    /// <summary>Adds the collected label with its length.</summary>
    /// <param name="label">The label, which is empty afterwards.</param>
    private void AddLabel(List<byte> label)
    {
        _message.Add((byte)label.Count);
        _message.AddRange(label);
        label.Clear();
    }

    /// <summary>Adds a 16-bit number.</summary>
    /// <param name="value">The number.</param>
    private void AddNumber(ushort value)
    {
        const int bitsPerByte = 8;
        _message.Add((byte)(value >> bitsPerByte));
        _message.Add((byte)value);
    }
}
