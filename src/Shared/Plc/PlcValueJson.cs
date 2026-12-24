// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Bridges.Reactive;
#else
namespace MQTTnet.Rx.Bridges;
#endif

/// <summary>Writes the values of several PLC variables as JSON without reflection.</summary>
internal static class PlcValueJson
{
    /// <summary>Writes the single values.</summary>
    private static readonly PlcJsonWriter ValueWriter = new(
        new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals },
        "Use the overload that takes a payload formatter.");

    /// <summary>Serializes PLC values as one JSON object.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="values">The values by variable name.</param>
    /// <returns>The JSON object. NaN and infinite numbers are written as named literals.</returns>
    /// <exception cref="NotSupportedException">A value has an application type and reflection is disabled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string Serialize<T>(IReadOnlyDictionary<string, T> values) =>
        PlcJsonWriter.Serialize(values, static (writer, content) =>
        {
            writer.WriteStartObject();
            foreach (var (name, value) in content)
            {
                writer.WritePropertyName(name);
                ValueWriter.WriteValue(writer, value, typeof(T));
            }

            writer.WriteEndObject();
        });
}
