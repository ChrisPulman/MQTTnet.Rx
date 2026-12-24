// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MQTTnet.Rx.Toolkit.Profiles;

/// <summary>Reads and writes files with connection profiles.</summary>
/// <param name="path">The file that contains the user's profiles.</param>
/// <param name="hasUnixPermissions">Whether files have Unix permissions, so that only the user can be allowed to read them.</param>
internal sealed class ConnectionProfileStore(string path, bool hasUnixPermissions)
{
    /// <summary>The name of the file in the application data folder.</summary>
    internal const string FileName = "connection-profiles.json";

    /// <summary>The suffix of an unreadable file that was kept aside.</summary>
    internal const string BackupSuffix = ".bak";

    /// <summary>The suffix of the file that replaces the previous one after it is complete.</summary>
    private const string TemporarySuffix = ".tmp";

    /// <summary>The member that contains the file format version.</summary>
    private const string VersionMember = "version";

    /// <summary>The member that contains the profiles.</summary>
    private const string ProfilesMember = "profiles";

    /// <summary>The newest file format that can be read.</summary>
    private const int Version = 1;

    /// <summary>Rejects repeated members instead of using one of them.</summary>
    private static readonly JsonDocumentOptions ReadOptions = new() { AllowDuplicateProperties = false, AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>Stores whether files have Unix permissions.</summary>
    [UnsupportedOSPlatformGuard("windows")]
    private readonly bool _hasUnixPermissions = hasUnixPermissions;

    /// <summary>Reads the profiles of a file.</summary>
    /// <param name="file">The file path.</param>
    /// <returns>The profiles.</returns>
    /// <exception cref="JsonException">The file does not contain profiles, or a newer Toolkit version wrote it.</exception>
    internal static List<ConnectionProfile> Import(string file)
    {
        var root = JsonNode.Parse(File.ReadAllText(file), null, ReadOptions) as JsonObject;
        if (root?[VersionMember] is not JsonValue number || !number.TryGetValue(out int version) || root[ProfilesMember] is not JsonArray items)
        {
            throw new JsonException("The file does not contain connection profiles.");
        }

        if (version > Version)
        {
            throw new JsonException($"The file has format version {version}, but this version of the Toolkit reads up to version {Version}.");
        }

        List<ConnectionProfile> profiles = [];
        foreach (var item in items)
        {
            profiles.Add(ConnectionProfile.Parse(item));
        }

        return profiles;
    }

    /// <summary>Writes profiles to a file. An existing file stays intact when writing fails.</summary>
    /// <param name="file">The file path.</param>
    /// <param name="profiles">The profiles.</param>
    internal void Export(string file, IReadOnlyList<ConnectionProfile> profiles)
    {
        var items = new JsonArray();
        foreach (var profile in profiles)
        {
            items.Add((JsonNode)profile.ToJson());
        }

        var temporary = file + TemporarySuffix;
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (_hasUnixPermissions)
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var stream = new FileStream(temporary, options))
        {
            using (var writer = new Utf8JsonWriter(stream, new() { Indented = true }))
            {
                new JsonObject { [VersionMember] = Version, [ProfilesMember] = items }.WriteTo(writer);
            }

            stream.Flush(true);
        }

        File.Move(temporary, file, true);
    }

    /// <summary>Reads the user's profiles. An unreadable file is renamed, so that the next save does not replace it.</summary>
    /// <returns>The profiles, or an empty list when there is no file.</returns>
    /// <exception cref="JsonException">The file does not contain profiles.</exception>
    internal List<ConnectionProfile> Load()
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            return Import(path);
        }
        catch (JsonException exception)
        {
            File.Move(path, path + BackupSuffix, true);
            throw new JsonException($"{exception.Message} The file was renamed to {path + BackupSuffix}.", exception);
        }
    }

    /// <summary>Replaces the user's profiles.</summary>
    /// <param name="profiles">The profiles.</param>
    internal void Save(IReadOnlyList<ConnectionProfile> profiles)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        Export(path, profiles);
    }
}
