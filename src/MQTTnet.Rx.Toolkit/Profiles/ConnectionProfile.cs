// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace MQTTnet.Rx.Toolkit.Profiles;

/// <summary>A named copy of the connection settings and the subscription settings.</summary>
internal sealed class ConnectionProfile
{
    /// <summary>The member that contains the profile name.</summary>
    private const string NameMember = "name";

    /// <summary>The member that lists the secrets left out of the profile.</summary>
    private const string OmittedMember = "omittedSecrets";

    /// <summary>Stores the settings. Members that this version does not know are kept.</summary>
    private readonly JsonObject _content;

    /// <summary>Initializes a new instance of the <see cref="ConnectionProfile"/> class.</summary>
    /// <param name="name">The profile name.</param>
    /// <param name="content">The settings, which this instance owns.</param>
    /// <param name="omittedSecrets">The names of the secrets that were left out.</param>
    /// <param name="problems">The names of the members that could not be used.</param>
    private ConnectionProfile(string name, JsonObject content, IReadOnlyList<string> omittedSecrets, IReadOnlyList<string> problems)
    {
        _content = content;
        Name = name;
        OmittedSecrets = omittedSecrets;
        Problems = problems;
    }

    /// <summary>Gets the profile name.</summary>
    internal string Name { get; }

    /// <summary>Gets the names of the secrets that were left out.</summary>
    internal IReadOnlyList<string> OmittedSecrets { get; }

    /// <summary>Gets the members of the file that could not be used and have their default values.</summary>
    internal IReadOnlyList<string> Problems { get; }

    /// <summary>Copies the values of the editors, including the secrets.</summary>
    /// <param name="name">The profile name.</param>
    /// <param name="editors">The editors.</param>
    /// <returns>The profile.</returns>
    internal static ConnectionProfile Capture(string name, ProfileEditors editors)
    {
        var content = new JsonObject();
        Read(editors, content);
        return new(name, content, [], []);
    }

    /// <summary>Reads a profile. Missing and unusable members get their default values.</summary>
    /// <param name="node">The JSON object.</param>
    /// <returns>The profile.</returns>
    /// <exception cref="JsonException">The node is not a profile with a name.</exception>
    internal static ConnectionProfile Parse(JsonNode? node)
    {
        if (node is not JsonObject content || ProfileLists.ReadText(content[NameMember]) is not { } name || string.IsNullOrWhiteSpace(name))
        {
            throw new JsonException("The file contains a profile without a name.");
        }

        List<string> omitted = [];
        foreach (var item in content[OmittedMember] as JsonArray ?? [])
        {
            if (ProfileLists.ReadText(item) is { } label)
            {
                omitted.Add(label);
            }
        }

        using var connection = new ViewModels.ConnectionOptionsViewModel();
        var editors = new ProfileEditors(connection, new());
        List<string> problems = [];
        foreach (var setting in ProfileSettings.All)
        {
            if (content[setting.Name] is { } value && !setting.Write(editors, value))
            {
                problems.Add(setting.Name);
            }
        }

        var copy = content.DeepClone().AsObject();
        Read(editors, copy);
        return new(name.Trim(), copy, omitted, problems);
    }

    /// <summary>Writes the settings into the editors. A setting that is not in the profile gets its default value.</summary>
    /// <param name="editors">The editors.</param>
    internal void Apply(ProfileEditors editors)
    {
        using var connection = new ViewModels.ConnectionOptionsViewModel();
        var defaults = new ProfileEditors(connection, new());
        foreach (var setting in ProfileSettings.All)
        {
            _ = setting.Write(editors, _content[setting.Name] ?? setting.Read(defaults));
        }
    }

    /// <summary>Copies the profile with another name.</summary>
    /// <param name="name">The new name.</param>
    /// <returns>The copy.</returns>
    internal ConnectionProfile Rename(string name) => new(name, _content.DeepClone().AsObject(), OmittedSecrets, Problems);

    /// <summary>Creates the JSON object written to the file.</summary>
    /// <returns>The JSON object.</returns>
    internal JsonObject ToJson()
    {
        var omitted = new JsonArray();
        foreach (var label in OmittedSecrets)
        {
            omitted.Add((JsonNode)JsonValue.Create(label));
        }

        var json = new JsonObject { [NameMember] = Name };
        foreach (var (name, value) in _content)
        {
            if (name is not (NameMember or OmittedMember))
            {
                json[name] = value?.DeepClone();
            }
        }

        json[OmittedMember] = omitted;
        return json;
    }

    /// <summary>Copies the profile without passwords, tokens and authentication data.</summary>
    /// <returns>The copy, which lists the secrets that were left out.</returns>
    internal ConnectionProfile WithoutSecrets()
    {
        var content = _content.DeepClone().AsObject();
        List<string> omitted = [.. OmittedSecrets];
        foreach (var setting in ProfileSettings.All)
        {
            if (setting.RemoveSecrets is not { } removeSecrets)
            {
                continue;
            }

            var value = content[setting.Name]!;
            var cleared = removeSecrets(value);
            if (JsonNode.DeepEquals(value, cleared))
            {
                continue;
            }

            content[setting.Name] = cleared;
            if (!omitted.Contains(setting.SecretLabel))
            {
                omitted.Add(setting.SecretLabel);
            }
        }

        return new(Name, content, omitted, Problems);
    }

    /// <summary>Reads every setting. A default that belongs to this computer is left out.</summary>
    /// <param name="editors">The editors.</param>
    /// <param name="content">Receives the settings.</param>
    private static void Read(ProfileEditors editors, JsonObject content)
    {
        using var connection = new ViewModels.ConnectionOptionsViewModel();
        var defaults = new ProfileEditors(connection, new());
        foreach (var setting in ProfileSettings.All)
        {
            var value = setting.Read(editors);
            if (setting.HasLocalDefault && JsonNode.DeepEquals(value, setting.Read(defaults)))
            {
                _ = content.Remove(setting.Name);
                continue;
            }

            content[setting.Name] = value;
        }
    }
}
