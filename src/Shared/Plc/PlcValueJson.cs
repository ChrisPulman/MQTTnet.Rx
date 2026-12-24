// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Bridges.Reactive;
#else
namespace MQTTnet.Rx.Bridges;
#endif

/// <summary>Serializes PLC values to JSON.</summary>
internal static class PlcValueJson
{
    /// <summary>The options that describe every supported value type.</summary>
    private static readonly JsonSerializerOptions Options =
        Lock(new(PlcValueJsonContext.Default.Options) { TypeInfoResolver = CreateResolver() });

    /// <summary>Serializes PLC values as one JSON object.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="values">The values by variable name.</param>
    /// <returns>The JSON object. NaN and infinite numbers are written as named literals.</returns>
    /// <exception cref="NotSupportedException">A value has an application type and reflection is disabled.</exception>
    internal static string Serialize<T>(IReadOnlyDictionary<string, T> values)
    {
#if NET11_0_OR_GREATER
        var valueType = Options.GetTypeInfo<T>();
#else
        var valueType = (JsonTypeInfo<T>)Options.GetTypeInfo(typeof(T));
#endif
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (name, value) in values)
            {
                writer.WritePropertyName(name);
                JsonSerializer.Serialize(writer, value, valueType);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Creates the source of JSON metadata.</summary>
    /// <returns>The generated metadata, followed by reflection for application types where the application allows it.</returns>
    internal static IJsonTypeInfoResolver CreateResolver() => JsonReflection.IsSupported
        ? JsonTypeInfoResolver.Combine(PlcValueJsonContext.Default, new DefaultJsonTypeInfoResolver())
        : PlcValueJsonContext.Default;

    /// <summary>Makes options read-only so that their metadata is cached.</summary>
    /// <param name="options">The options to lock.</param>
    /// <returns>The locked options.</returns>
    private static JsonSerializerOptions Lock(JsonSerializerOptions options)
    {
        options.MakeReadOnly();
        return options;
    }
}
