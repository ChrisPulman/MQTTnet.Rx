// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Converts MQTT user properties to and from JSON objects with a name and a Base64 value.</summary>
/// <remarks>Objects that hold a text <c>Value</c> instead of a Base64 <c>ValueBuffer</c> can also be read.</remarks>
public sealed class MqttUserPropertiesJsonConverter : JsonConverter<List<MqttUserProperty>>
{
    /// <summary>The JSON property that holds the name.</summary>
    private const string NameProperty = "Name";

    /// <summary>The JSON property that holds the text value.</summary>
    private const string TextProperty = "Value";

    /// <summary>The JSON property that holds the Base64 value.</summary>
    private const string BufferProperty = "ValueBuffer";

    /// <inheritdoc/>
    public override List<MqttUserProperty> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        RequireToken(ref reader, JsonTokenType.StartArray);
        var properties = new List<MqttUserProperty>();
        for (_ = reader.Read(); reader.TokenType != JsonTokenType.EndArray; _ = reader.Read())
        {
            properties.Add(ReadProperty(ref reader));
        }

        return properties;
    }

    /// <inheritdoc/>
    public override void Write(
        Utf8JsonWriter writer,
        List<MqttUserProperty> value,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        writer.WriteStartArray();
        foreach (var property in value)
        {
            writer.WriteStartObject();
            writer.WriteString(NameProperty, property.Name);
            writer.WriteBase64String(BufferProperty, property.ValueBuffer.Span);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    /// <summary>Reads one user property.</summary>
    /// <param name="reader">The reader positioned at the start of the object.</param>
    /// <returns>The user property.</returns>
    /// <exception cref="JsonException">The object has no name or is not an object.</exception>
    private static MqttUserProperty ReadProperty(ref Utf8JsonReader reader)
    {
        RequireToken(ref reader, JsonTokenType.StartObject);
        string? name = null;
        string? text = null;
        byte[]? buffer = null;
        for (_ = reader.Read(); reader.TokenType != JsonTokenType.EndObject; _ = reader.Read())
        {
            var property = reader.GetString();
            _ = reader.Read();
            switch (property)
            {
                case NameProperty:
                    {
                        name = reader.GetString();
                        break;
                    }

                case BufferProperty:
                    {
                        buffer = reader.GetBytesFromBase64();
                        break;
                    }

                case TextProperty:
                    {
                        text = reader.GetString();
                        break;
                    }

                default:
                    {
                        reader.Skip();
                        break;
                    }
            }
        }

        return new(
            name ?? throw new JsonException("An MQTT user property has no name."),
            new ReadOnlyMemory<byte>(buffer ?? Encoding.UTF8.GetBytes(text ?? string.Empty)));
    }

    /// <summary>Requires a token at the current position.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="expected">The required token.</param>
    /// <exception cref="JsonException">The reader is positioned at another token.</exception>
    private static void RequireToken(ref Utf8JsonReader reader, JsonTokenType expected)
    {
        if (reader.TokenType != expected)
        {
            throw new JsonException($"Expected {expected} in the MQTT user properties but found {reader.TokenType}.");
        }
    }
}
