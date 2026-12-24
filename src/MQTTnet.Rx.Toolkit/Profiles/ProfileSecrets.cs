// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace MQTTnet.Rx.Toolkit.Profiles;

/// <summary>Copies profile values without passwords, tokens and authentication data.</summary>
internal static class ProfileSecrets
{
    /// <summary>The characters after which an address contains no server name or path.</summary>
    private static readonly SearchValues<char> AddressEnds = SearchValues.Create("?#");

    /// <summary>The parts of property names that suggest a secret.</summary>
    private static readonly string[] SensitiveNames = ["auth", "credential", "key", "password", "pwd", "secret", "signature", "token"];

    /// <summary>Removes the user information and the query from an address, because both can grant access.</summary>
    /// <param name="address">The address.</param>
    /// <returns>The address without these parts.</returns>
    internal static string RemoveFromAddress(string address)
    {
        const string separator = "://";
        var end = address.AsSpan().IndexOfAny(AddressEnds);
        var text = end < 0 ? address : address[..end];
        var scheme = text.IndexOf(separator, StringComparison.Ordinal);
        var start = scheme < 0 ? 0 : scheme + separator.Length;
        var path = text.IndexOf('/', start);
        var host = text.AsSpan(start, (path < 0 ? text.Length : path) - start);
        var user = host.LastIndexOf('@');
        return user < 0 ? text : string.Concat(text.AsSpan(0, start), text.AsSpan(start + user + 1));
    }

    /// <summary>Clears the values of user properties whose names suggest a secret.</summary>
    /// <param name="properties">The JSON list.</param>
    /// <returns>The copied list.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static JsonNode RemoveFromProperties(JsonNode properties) =>
        Clear(properties, ProfileLists.ValueMember, static item => IsSensitive(item[ProfileLists.NameMember]!.GetValue<string>()));

    /// <summary>Clears the data of every authentication step.</summary>
    /// <param name="steps">The JSON list.</param>
    /// <returns>The copied list.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static JsonNode RemoveFromSteps(JsonNode steps) => Clear(steps, ProfileLists.DataMember, static _ => true);

    /// <summary>Clears one member of the selected items.</summary>
    /// <param name="list">The JSON list.</param>
    /// <param name="member">The cleared member.</param>
    /// <param name="isSecret">Selects the items.</param>
    /// <returns>The copied list.</returns>
    private static JsonArray Clear(JsonNode list, string member, Predicate<JsonObject> isSecret)
    {
        var copy = list.DeepClone().AsArray();
        foreach (var node in copy)
        {
            var item = node!.AsObject();
            if (isSecret(item))
            {
                item[member] = string.Empty;
            }
        }

        return copy;
    }

    /// <summary>Determines whether a property name suggests a secret.</summary>
    /// <param name="name">The property name.</param>
    /// <returns><see langword="true"/> when the value should not be stored without consent.</returns>
    private static bool IsSensitive(string name)
    {
        foreach (var part in SensitiveNames)
        {
            if (name.Contains(part, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
