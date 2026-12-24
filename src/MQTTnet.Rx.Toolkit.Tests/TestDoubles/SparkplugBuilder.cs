// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Creates Sparkplug B payloads.</summary>
internal sealed class SparkplugBuilder
{
    /// <summary>The field type of a number of variable length.</summary>
    internal const int Varint = 0;

    /// <summary>The field type of a number of 64 bits.</summary>
    internal const int Fixed64 = 1;

    /// <summary>The field type of texts and nested messages.</summary>
    internal const int Length = 2;

    /// <summary>The field type of a number of 32 bits.</summary>
    internal const int Fixed32 = 5;

    /// <summary>The number of bits that contain the type of a field.</summary>
    private const int TypeBits = 3;

    /// <summary>Stores the bytes.</summary>
    private readonly List<byte> _bytes = [];

    /// <summary>Creates a payload with a time and a sequence number.</summary>
    /// <param name="timestamp">The time.</param>
    /// <param name="sequence">The sequence number.</param>
    /// <returns>The builder.</returns>
    internal static SparkplugBuilder Create(ulong timestamp, ulong sequence)
    {
        const int timestampField = 1;
        const int sequenceField = 3;
        return new SparkplugBuilder().Number(timestampField, timestamp).Number(sequenceField, sequence);
    }

    /// <summary>Adds bytes without a field.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>This builder.</returns>
    internal SparkplugBuilder Append(params ReadOnlySpan<byte> bytes)
    {
        _bytes.AddRange(bytes);
        return this;
    }

    /// <summary>Adds the start of a field.</summary>
    /// <param name="field">The field number.</param>
    /// <param name="type">The field type.</param>
    /// <returns>This builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SparkplugBuilder Tag(int field, int type) => Varying(((ulong)field << TypeBits) | (uint)type);

    /// <summary>Adds a metric.</summary>
    /// <param name="name">The name, or an empty string.</param>
    /// <param name="alias">The alias, or null.</param>
    /// <param name="type">The data type, or zero.</param>
    /// <param name="write">Adds the value.</param>
    /// <returns>This builder.</returns>
    internal SparkplugBuilder Metric(string name, ulong? alias, int type, Action<SparkplugBuilder> write)
    {
        const int metricField = 2;
        const int nameField = 1;
        const int aliasField = 2;
        const int typeField = 4;
        var metric = new SparkplugBuilder();
        if (name.Length != 0)
        {
            _ = metric.Text(nameField, name);
        }

        if (alias is { } number)
        {
            _ = metric.Number(aliasField, number);
        }

        if (type != 0)
        {
            _ = metric.Number(typeField, (ulong)type);
        }

        write(metric);
        return Nested(metricField, metric.ToArray());
    }

    /// <summary>Adds a nested message or bytes.</summary>
    /// <param name="field">The field number.</param>
    /// <param name="bytes">The bytes.</param>
    /// <returns>This builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SparkplugBuilder Nested(int field, byte[] bytes) => Tag(field, Length).Varying((ulong)bytes.Length).Append(bytes);

    /// <summary>Adds a number of variable length.</summary>
    /// <param name="field">The field number.</param>
    /// <param name="value">The number.</param>
    /// <returns>This builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SparkplugBuilder Number(int field, ulong value) => Tag(field, Varint).Varying(value);

    /// <summary>Adds a text.</summary>
    /// <param name="field">The field number.</param>
    /// <param name="value">The text.</param>
    /// <returns>This builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SparkplugBuilder Text(int field, string value) => Nested(field, Encoding.UTF8.GetBytes(value));

    /// <summary>Copies the payload.</summary>
    /// <returns>The bytes.</returns>
    internal byte[] ToArray() => [.. _bytes];

    /// <summary>Adds a number of variable length without a field.</summary>
    /// <param name="value">The number.</param>
    /// <returns>This builder.</returns>
    private SparkplugBuilder Varying(ulong value)
    {
        const int bits = 7;
        const int more = 0x80;
        while (value >= more)
        {
            _bytes.Add((byte)(value | more));
            value >>= bits;
        }

        _bytes.Add((byte)value);
        return this;
    }
}
