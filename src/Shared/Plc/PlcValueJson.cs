// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Collections.Frozen;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Bridges.Reactive;
#else
namespace MQTTnet.Rx.Bridges;
#endif

/// <summary>Writes PLC values as JSON without reflection.</summary>
internal static class PlcValueJson
{
    /// <summary>The options for values whose type is defined by the application.</summary>
    private static readonly JsonSerializerOptions ApplicationValueOptions =
        new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    /// <summary>The writers of the types that the PLC drivers deliver. One-dimensional arrays of these types need no entry.</summary>
    private static readonly FrozenDictionary<Type, Action<Utf8JsonWriter, object>> Writers =
        new Dictionary<Type, Action<Utf8JsonWriter, object>>
        {
            [typeof(bool)] = static (writer, value) => writer.WriteBooleanValue((bool)value),
            [typeof(sbyte)] = WriteExactNumber,
            [typeof(byte)] = WriteExactNumber,
            [typeof(short)] = WriteExactNumber,
            [typeof(ushort)] = WriteExactNumber,
            [typeof(int)] = WriteExactNumber,
            [typeof(uint)] = WriteExactNumber,
            [typeof(long)] = WriteExactNumber,
            [typeof(ulong)] = WriteExactNumber,
            [typeof(decimal)] = WriteExactNumber,
            [typeof(float)] = WriteSingle,
            [typeof(double)] = WriteDouble,
            [typeof(char)] = WriteText,
            [typeof(string)] = WriteText,
            [typeof(TimeSpan)] = WriteText,
            [typeof(DateTime)] = static (writer, value) => writer.WriteStringValue((DateTime)value),
            [typeof(DateTimeOffset)] = static (writer, value) => writer.WriteStringValue((DateTimeOffset)value),
            [typeof(byte[])] = static (writer, value) => writer.WriteBase64StringValue((byte[])value),
        }.ToFrozenDictionary();

    /// <summary>Serializes PLC values as one JSON object.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="values">The values by variable name.</param>
    /// <returns>The JSON object. NaN and infinite numbers are written as named literals.</returns>
    /// <exception cref="NotSupportedException">A value has an application type and reflection is disabled.</exception>
    internal static string Serialize<T>(IReadOnlyDictionary<string, T> values)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (name, value) in values)
            {
                writer.WritePropertyName(name);
                WriteValue(writer, value, typeof(T));
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Writes one value.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="value">The value to write.</param>
    /// <param name="declaredType">The type under which the value was declared.</param>
    /// <exception cref="NotSupportedException">The value has an application type and reflection is disabled.</exception>
    private static void WriteValue(Utf8JsonWriter writer, object? value, Type declaredType)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else if (Writers.TryGetValue(value.GetType(), out var write))
        {
            write(writer, value);
        }
        else if (value is Array { Rank: 1 } array)
        {
            WriteArray(writer, array);
        }
        else
        {
            WriteApplicationValue(writer, value, declaredType);
        }
    }

    /// <summary>Writes an integer or decimal number.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="value">The number, which a decimal represents exactly.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void WriteExactNumber(Utf8JsonWriter writer, object value) =>
        writer.WriteNumberValue(Convert.ToDecimal(value, CultureInfo.InvariantCulture));

    /// <summary>Writes a single-precision number.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="value">The number.</param>
    private static void WriteSingle(Utf8JsonWriter writer, object value)
    {
        var number = (float)value;
        if (float.IsFinite(number))
        {
            writer.WriteNumberValue(number);
        }
        else
        {
            WriteText(writer, value);
        }
    }

    /// <summary>Writes a double-precision number.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="value">The number.</param>
    private static void WriteDouble(Utf8JsonWriter writer, object value)
    {
        var number = (double)value;
        if (double.IsFinite(number))
        {
            writer.WriteNumberValue(number);
        }
        else
        {
            WriteText(writer, value);
        }
    }

    /// <summary>Writes a value as a JSON string.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="value">The value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void WriteText(Utf8JsonWriter writer, object value) =>
        writer.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture));

    /// <summary>Writes an array element by element.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="array">The array.</param>
    /// <exception cref="NotSupportedException">An element has an application type and reflection is disabled.</exception>
    private static void WriteArray(Utf8JsonWriter writer, Array array)
    {
        var elementType = array.GetType().GetElementType()!;
        writer.WriteStartArray();
        foreach (var element in array)
        {
            WriteValue(writer, element, elementType);
        }

        writer.WriteEndArray();
    }

    /// <summary>Writes a value whose type is defined by the application.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="value">The value to write.</param>
    /// <param name="declaredType">The type under which the value was declared.</param>
    /// <exception cref="NotSupportedException">Reflection is disabled.</exception>
    private static void WriteApplicationValue(Utf8JsonWriter writer, object value, Type declaredType)
    {
        if (!JsonReflection.IsSupported)
        {
            throw new NotSupportedException(
                $"Values of type '{value.GetType()}' need reflection-based JSON, which this application disables. Use the overload that takes a payload formatter.");
        }

        JsonSerializer.Serialize(writer, value, declaredType, ApplicationValueOptions);
    }
}
