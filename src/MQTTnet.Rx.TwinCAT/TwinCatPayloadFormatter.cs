// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Formats TwinCAT values as MQTT payload text.</summary>
internal static class TwinCatPayloadFormatter
{
    /// <summary>The options for structures, whose types are defined by the application.</summary>
    private static readonly JsonSerializerOptions StructureOptions =
        new() { IncludeFields = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    /// <summary>Formats a scalar as invariant text and every other value as JSON.</summary>
    /// <typeparam name="T">The declared value type.</typeparam>
    /// <param name="value">The value to format.</param>
    /// <returns>The payload. JSON numbers that are NaN or infinite are written as named literals.</returns>
    /// <exception cref="NotSupportedException">The value has an application type and JSON reflection is disabled.</exception>
    internal static string Format<T>(T value) =>
        value switch
        {
            null => "null",
            string text => text,
            bool or char or decimal or Enum => ToText(value),
            _ when value.GetType().IsPrimitive => ToText(value),
            _ => ToJson(value, typeof(T)),
        };

    /// <summary>Formats a value as invariant text.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string ToText(object value) => Convert.ToString(value, CultureInfo.InvariantCulture)!;

    /// <summary>Formats a value as JSON.</summary>
    /// <param name="value">The value.</param>
    /// <param name="declaredType">The type under which the value was declared.</param>
    /// <returns>The JSON text.</returns>
    /// <exception cref="NotSupportedException">The value has an application type and JSON reflection is disabled.</exception>
    private static string ToJson(object value, Type declaredType)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            WriteValue(writer, value, declaredType);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Writes one value. Only application types need reflection.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="value">The value.</param>
    /// <param name="declaredType">The type under which the value was declared.</param>
    /// <exception cref="NotSupportedException">The value has an application type and JSON reflection is disabled.</exception>
    private static void WriteValue(Utf8JsonWriter writer, object? value, Type declaredType)
    {
        switch (value)
        {
            case null:
            {
                writer.WriteNullValue();
                break;
            }

            case bool boolean:
            {
                writer.WriteBooleanValue(boolean);
                break;
            }

            case string or char or TimeSpan or double.NaN or double.PositiveInfinity or double.NegativeInfinity
                or float.NaN or float.PositiveInfinity or float.NegativeInfinity:
            {
                writer.WriteStringValue(ToText(value));
                break;
            }

            case DateTime dateTime:
            {
                writer.WriteStringValue(dateTime);
                break;
            }

            case DateTimeOffset dateTimeOffset:
            {
                writer.WriteStringValue(dateTimeOffset);
                break;
            }

            case byte[] bytes when bytes.GetType() == typeof(byte[]):
            {
                writer.WriteBase64StringValue(bytes);
                break;
            }

            case Array { Rank: 1 } array:
            {
                WriteArray(writer, array);
                break;
            }

            default:
            {
                WriteNumberOrStructure(writer, value, declaredType);
                break;
            }
        }
    }

    /// <summary>Writes an array element by element.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="array">The array.</param>
    /// <exception cref="NotSupportedException">An element has an application type and JSON reflection is disabled.</exception>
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

    /// <summary>Writes a finite number, or a value whose type is defined by the application.</summary>
    /// <param name="writer">The destination.</param>
    /// <param name="value">The value.</param>
    /// <param name="declaredType">The type under which the value was declared.</param>
    /// <exception cref="NotSupportedException">The value has an application type and JSON reflection is disabled.</exception>
    private static void WriteNumberOrStructure(Utf8JsonWriter writer, object value, Type declaredType)
    {
        if (value is decimal || value.GetType().IsPrimitive)
        {
            writer.WriteRawValue(ToText(value));
            return;
        }

        if (!JsonReflection.IsSupported)
        {
            throw new NotSupportedException(
                $"Values of type '{value.GetType()}' need reflection-based JSON, which this application disables. Use the overload that takes JSON metadata.");
        }

        JsonSerializer.Serialize(writer, value, declaredType, StructureOptions);
    }
}
