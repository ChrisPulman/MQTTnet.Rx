// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Provides JSON serialization extensions used by the Modbus bridge.</summary>
public static class SerializationExtensions
{
    /// <summary>Explains why the overloads without JSON metadata are unsafe in trimmed applications.</summary>
    internal const string ReflectionMessage = "The JSON metadata is created with reflection. Use the overload that takes a JsonTypeInfo<T>.";

    /// <summary>Extends typed values with JSON serialization.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value to serialize.</param>
    extension<T>(T value)
    {
        /// <summary>Serializes the value to JSON without reflection.</summary>
        /// <param name="typeInfo">The JSON metadata of the value type, usually from a source-generated context.</param>
        /// <returns>The JSON representation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public string Serialize(JsonTypeInfo<T> typeInfo) => JsonSerializer.Serialize(value, typeInfo);
    }

    /// <summary>Extends values with JSON serialization.</summary>
    /// <param name="value">The value to serialize.</param>
    extension(object? value)
    {
        /// <summary>Serializes the value to JSON.</summary>
        /// <returns>The JSON representation.</returns>
        [RequiresUnreferencedCode(ReflectionMessage)]
        [RequiresDynamicCode(ReflectionMessage)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public string Serialize() => JsonSerializer.Serialize(value);
    }

    /// <summary>Extends JSON strings with typed deserialization.</summary>
    /// <param name="value">The JSON string.</param>
    extension(string value)
    {
        /// <summary>Deserializes the JSON string.</summary>
        /// <typeparam name="T">The destination type.</typeparam>
        /// <param name="typeWitness">Values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>The deserialized value.</returns>
        [RequiresUnreferencedCode(ReflectionMessage)]
        [RequiresDynamicCode(ReflectionMessage)]
        public T? DeSerialize<T>(params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(value);
            return JsonSerializer.Deserialize<T>(value);
        }

        /// <summary>Deserializes the JSON string without reflection.</summary>
        /// <typeparam name="T">The destination type.</typeparam>
        /// <param name="typeInfo">The JSON metadata of the destination type, usually from a source-generated context.</param>
        /// <returns>The deserialized value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T? DeSerialize<T>(JsonTypeInfo<T> typeInfo) => JsonSerializer.Deserialize(value, typeInfo);
    }
}
