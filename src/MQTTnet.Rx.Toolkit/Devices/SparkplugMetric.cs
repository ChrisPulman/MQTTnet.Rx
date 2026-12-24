// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Contains a metric of a Sparkplug B payload.</summary>
/// <param name="Name">The name, or an empty string when only the alias identifies the metric.</param>
/// <param name="Alias">The alias, or null.</param>
/// <param name="DataType">The data type, or zero when the payload does not contain it.</param>
/// <param name="IsNull">Whether the metric has no value.</param>
/// <param name="ValueField">The number of the field that contains the value, or zero.</param>
/// <param name="Number">The bits of a number.</param>
/// <param name="Text">The text, or the size of a value that is not a number.</param>
internal sealed record SparkplugMetric(string Name, ulong? Alias, SparkplugDataType DataType, bool IsNull, int ValueField, ulong Number, string Text)
{
    /// <summary>The first field that can contain the value.</summary>
    private const int IntField = 10;

    /// <summary>The last field that can contain the value.</summary>
    private const int ExtensionField = 19;

    /// <summary>The field of a truth value.</summary>
    private const int BooleanField = 14;

    /// <summary>The field of a floating point number of 64 bits.</summary>
    private const int DoubleField = 13;

    /// <summary>The field of a floating point number of 32 bits.</summary>
    private const int FloatField = 12;

    /// <summary>The field of a text.</summary>
    private const int TextField = 15;

    /// <summary>Reads a metric.</summary>
    /// <param name="data">The nested message.</param>
    /// <returns>The metric.</returns>
    /// <exception cref="FormatException">The payload is damaged.</exception>
    internal static SparkplugMetric Read(ReadOnlySpan<byte> data)
    {
        const int nameField = 1;
        const int aliasField = 2;
        const int typeField = 4;
        const int nullField = 7;
        var metric = new SparkplugMetric(string.Empty, null, SparkplugDataType.Unknown, false, 0, 0, string.Empty);
        var reader = new ProtobufReader(data);
        while (reader.Read())
        {
            metric = reader.Field switch
            {
                nameField => metric with { Name = Encoding.UTF8.GetString(reader.Bytes) },
                aliasField => metric with { Alias = reader.Number },
                typeField => metric with { DataType = (SparkplugDataType)reader.Number },
                nullField => metric with { IsNull = reader.Number != 0 },
                TextField => metric with { ValueField = TextField, Text = Encoding.UTF8.GetString(reader.Bytes) },
                >= IntField and <= ExtensionField => metric with
                {
                    ValueField = (int)reader.Field,
                    Number = reader.Number,
                    Text = string.Create(CultureInfo.InvariantCulture, $"{reader.Bytes.Length} bytes"),
                },
                _ => metric,
            };
        }

        return metric;
    }

    /// <summary>Converts the value to text. The data type decides how the bits of a number are shown.</summary>
    /// <returns>The text, or an empty string when the metric contains no value.</returns>
    internal string Format()
    {
        if (IsNull)
        {
            return "null";
        }

        return ValueField switch
        {
            0 => string.Empty,
            IntField or IntField + 1 => FormatInteger(),
            FloatField => BitConverter.UInt32BitsToSingle((uint)Number).ToString(CultureInfo.InvariantCulture),
            DoubleField => BitConverter.UInt64BitsToDouble(Number).ToString(CultureInfo.InvariantCulture),
            BooleanField => Number == 0 ? "false" : "true",
            _ => DeviceMessage.Shorten(Text),
        };
    }

    /// <summary>Converts a whole number or a time to text.</summary>
    /// <returns>The text.</returns>
    private string FormatInteger()
    {
        // Signed numbers are sent as the bits of an unsigned number.
        IFormattable value = DataType switch
        {
            SparkplugDataType.Int8 => (sbyte)Number,
            SparkplugDataType.Int16 => (short)Number,
            SparkplugDataType.Int32 => (int)Number,
            SparkplugDataType.Int64 => (long)Number,
            SparkplugDataType.DateTime when Number <= (ulong)DateTimeOffset.MaxValue.ToUnixTimeMilliseconds() => DateTimeOffset.FromUnixTimeMilliseconds((long)Number),
            _ => Number,
        };
        return value.ToString(value is DateTimeOffset ? "O" : null, CultureInfo.InvariantCulture);
    }
}
