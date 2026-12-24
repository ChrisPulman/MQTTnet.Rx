// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Reads texts from JSON payloads that can have any content.</summary>
internal static class JsonText
{
    /// <summary>Selects a text or its replacement.</summary>
    /// <param name="text">The text.</param>
    /// <param name="replacement">The replacement for an empty text.</param>
    /// <returns>The selected text.</returns>
    internal static string Choose(string text, string replacement) => text.Length == 0 ? replacement : text;

    /// <summary>Finds a member.</summary>
    /// <param name="json">The object, or another value.</param>
    /// <param name="name">The name.</param>
    /// <returns>The member, or an undefined value.</returns>
    internal static JsonElement Find(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) ? value : default;

    /// <summary>Finds a member that has a long and a short name.</summary>
    /// <param name="json">The object, or another value.</param>
    /// <param name="name">The name.</param>
    /// <param name="abbreviation">The short name.</param>
    /// <returns>The member, or an undefined value.</returns>
    internal static JsonElement Find(JsonElement json, string name, string abbreviation)
    {
        var value = Find(json, name);
        return value.ValueKind == JsonValueKind.Undefined ? Find(json, abbreviation) : value;
    }

    /// <summary>Reads a member as text.</summary>
    /// <param name="json">The object, or another value.</param>
    /// <param name="name">The name.</param>
    /// <returns>The text, or an empty string when the member is missing or is not a text or a number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string Get(JsonElement json, string name) => ToText(Find(json, name));

    /// <summary>Reads a member that has a long and a short name as text.</summary>
    /// <param name="json">The object, or another value.</param>
    /// <param name="name">The name.</param>
    /// <param name="abbreviation">The short name.</param>
    /// <returns>The text, or an empty string when the member is missing or is not a text or a number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string Get(JsonElement json, string name, string abbreviation) => ToText(Find(json, name, abbreviation));

    /// <summary>Joins the known parts of a description.</summary>
    /// <param name="parts">The parts, which can be empty.</param>
    /// <returns>The parts with a space between them.</returns>
    internal static string Join(params ReadOnlySpan<string> parts)
    {
        var text = string.Empty;
        foreach (var part in parts)
        {
            text = text.Length == 0 || part.Length == 0 ? text + part : $"{text} {part}";
        }

        return text;
    }

    /// <summary>Reads a payload.</summary>
    /// <param name="payload">The payload.</param>
    /// <returns>The object, or an undefined value when the payload is not a JSON object.</returns>
    internal static JsonElement Parse(byte[] payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : default;
        }
        catch (JsonException)
        {
            return default;
        }
    }

    /// <summary>Converts a value to text.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, or an empty string for other values than texts and numbers.</returns>
    internal static string ToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.Number => value.GetRawText(),
        _ => string.Empty,
    };
}
