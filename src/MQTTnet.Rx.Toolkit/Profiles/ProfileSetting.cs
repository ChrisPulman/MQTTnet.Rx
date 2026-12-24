// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace MQTTnet.Rx.Toolkit.Profiles;

/// <summary>Maps one editor value to a member of a saved profile.</summary>
/// <param name="Name">The member name in the file.</param>
/// <param name="Read">Reads the value from the editors.</param>
/// <param name="Write">Writes a value into the editors and returns whether it could be used. An unusable value changes nothing.</param>
internal sealed record ProfileSetting(
    string Name,
    Func<ProfileEditors, JsonNode> Read,
    Func<ProfileEditors, JsonNode, bool> Write)
{
    /// <summary>Gets a value indicating whether the default belongs to this computer, so that a profile must not carry it to another one.</summary>
    public bool HasLocalDefault { get; init; }

    /// <summary>Gets the function that copies a value without its secrets, or null when the value cannot contain any.</summary>
    public Func<JsonNode, JsonNode>? RemoveSecrets { get; init; }

    /// <summary>Gets the name shown to the user when a secret is left out.</summary>
    public string SecretLabel { get; init; } = string.Empty;
}
