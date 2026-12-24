// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Engineering;

/// <summary>Describes one public type and its members.</summary>
/// <param name="Name">The type name with its namespace and containing types.</param>
/// <param name="Declaration">The signature of the type.</param>
/// <param name="Members">The signatures of the public and protected members.</param>
internal sealed record PublicApiType(string Name, string Declaration, List<string> Members)
{
    /// <summary>Gets the name without the namespace.</summary>
    internal string ShortName => Name[(Name.LastIndexOf('.') + 1)..];

    /// <summary>Gets the identifier of the HTML anchor.</summary>
    internal string Anchor => $"api-{Name.Replace('.', '-').ToLowerInvariant()}";
}
