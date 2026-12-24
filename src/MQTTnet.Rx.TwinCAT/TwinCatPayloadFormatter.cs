// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Formats TwinCAT values as MQTT payload text.</summary>
internal static class TwinCatPayloadFormatter
{
    /// <summary>Writes arrays, dates and structures. The types of the structures are defined by the application.</summary>
    private static readonly PlcJsonWriter ValueWriter = new(
        new() { IncludeFields = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals },
        "Use the overload that takes JSON metadata.");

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
            _ => PlcJsonWriter.Serialize(value, static (writer, content) => ValueWriter.WriteValue(writer, content, typeof(T))),
        };

    /// <summary>Formats a value as invariant text.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string ToText(object value) => Convert.ToString(value, CultureInfo.InvariantCulture)!;
}
