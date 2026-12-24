// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Configuration;

/// <summary>Reads and writes the dashboard layout file.</summary>
/// <param name="path">The file path.</param>
internal sealed class DashboardLayoutStore(string path)
{
    /// <summary>Stores the suffix of the copy kept when a layout file cannot be read.</summary>
    internal const string BackupSuffix = ".bak";

    /// <summary>Stores the suffix of the file written before it replaces the layout file.</summary>
    private const string TemporarySuffix = ".tmp";

    /// <summary>Gets the path used by the application. The folder may not exist yet.</summary>
    internal static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "MQTTnet.Rx.Toolkit",
        "dashboard-layout.json");

    /// <summary>Gets the path of another file in the folder of the layout file.</summary>
    /// <param name="fileName">The file name.</param>
    /// <returns>The path.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal string GetSibling(string fileName) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, fileName);

    /// <summary>Reads the saved tiles. An unreadable file is copied first, because the next save replaces it.</summary>
    /// <returns>The saved tiles, or an empty array when there is no file.</returns>
    /// <exception cref="JsonException">The file does not contain a layout.</exception>
    internal DashboardTileLayout[] Load()
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), ToolkitJsonContext.Default.DashboardTileLayoutArray) ?? [];
        }
        catch (JsonException)
        {
            File.Copy(path, path + BackupSuffix, true);
            throw;
        }
    }

    /// <summary>Replaces the saved tiles. The previous file stays intact when writing fails.</summary>
    /// <param name="layouts">The tiles in display order.</param>
    internal void Save(DashboardTileLayout[] layouts)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + TemporarySuffix;
        File.WriteAllText(temporary, JsonSerializer.Serialize(layouts, ToolkitJsonContext.Default.DashboardTileLayoutArray));
        File.Move(temporary, path, true);
    }
}
