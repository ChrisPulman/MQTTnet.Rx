// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace MQTTnet.Rx.Engineering;

/// <summary>Checks that a package directory holds exactly the published package family.</summary>
internal static class PackageLayout
{
    /// <summary>Stores the package IDs that every release must contain.</summary>
    private static readonly HashSet<string> ExpectedPackageIds =
    [
        with(StringComparer.Ordinal),
        "MQTTnet.Rx.ABPlc",
        "MQTTnet.Rx.ABPlc.Reactive",
        "MQTTnet.Rx.AspNetCore",
        "MQTTnet.Rx.AspNetCore.Reactive",
        "MQTTnet.Rx.Client",
        "MQTTnet.Rx.Client.Reactive",
        "MQTTnet.Rx.Extensions.Rpc",
        "MQTTnet.Rx.Extensions.Rpc.Reactive",
        "MQTTnet.Rx.Extensions.TopicTemplate",
        "MQTTnet.Rx.Extensions.TopicTemplate.Reactive",
        "MQTTnet.Rx.Mitsubishi",
        "MQTTnet.Rx.Mitsubishi.Reactive",
        "MQTTnet.Rx.Modbus",
        "MQTTnet.Rx.Modbus.Reactive",
        "MQTTnet.Rx.OmronPlc",
        "MQTTnet.Rx.OmronPlc.Reactive",
        "MQTTnet.Rx.S7Plc",
        "MQTTnet.Rx.S7Plc.Reactive",
        "MQTTnet.Rx.Server",
        "MQTTnet.Rx.Server.Reactive",
        "MQTTnet.Rx.SerialPort",
        "MQTTnet.SerialPort.Reactive",
        "MQTTnet.Rx.TwinCAT",
        "MQTTnet.TwinCATRx.Reactive",
    ];

    /// <summary>Validates every package in a directory.</summary>
    /// <param name="packageDirectory">The directory that contains the packages.</param>
    /// <param name="output">Receives the verified package list.</param>
    /// <returns>A task that completes when the package family has been verified.</returns>
    /// <exception cref="ScriptException">Thrown when a package is missing, duplicated, unexpected, or malformed.</exception>
    internal static async Task VerifyAsync(string packageDirectory, TextWriter output)
    {
        var packages = Directory.Exists(packageDirectory)
            ? Array.FindAll(
                Directory.GetFiles(packageDirectory, "*.nupkg"),
                static path => !path.EndsWith(".symbols.nupkg", StringComparison.OrdinalIgnoreCase))
            : [];
        if (packages.Length == 0)
        {
            throw new ScriptException($"No NuGet packages found in '{packageDirectory}'.");
        }

        Array.Sort(packages, StringComparer.Ordinal);
        var discovered = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var package in packages)
        {
            var fileName = Path.GetFileName(package);
            try
            {
                var identifier = ReadPackageId(package, fileName);
                if (!discovered.TryAdd(identifier, fileName))
                {
                    errors.Add($"duplicate package ID {identifier}: {discovered[identifier]}, {fileName}");
                }
            }
            catch (Exception exception) when (exception is ScriptException or IOException or InvalidDataException or XmlException)
            {
                errors.Add($"{fileName}: {exception.Message}");
            }
        }

        AddDifferences(errors, "missing", ExpectedPackageIds, discovered.Keys);
        AddDifferences(errors, "unexpected", discovered.Keys, ExpectedPackageIds);
        if (errors.Count > 0)
        {
            throw new ScriptException(string.Join(Environment.NewLine, errors));
        }

        foreach (var (identifier, fileName) in discovered)
        {
            await output.WriteLineAsync($"{identifier}: {fileName}").ConfigureAwait(false);
        }

        await output.WriteLineAsync($"verified {discovered.Count} MQTTnet.Rx packages").ConfigureAwait(false);
    }

    /// <summary>Records identifiers present in only one of two sets.</summary>
    /// <param name="errors">The error list to extend.</param>
    /// <param name="kind">The kind of difference.</param>
    /// <param name="source">The identifiers to check.</param>
    /// <param name="other">The identifiers that should contain them.</param>
    private static void AddDifferences(List<string> errors, string kind, ICollection<string> source, ICollection<string> other)
    {
        var start = errors.Count;
        foreach (var identifier in source)
        {
            if (!other.Contains(identifier))
            {
                errors.Add($"{kind} package ID: {identifier}");
            }
        }

        errors.Sort(start, errors.Count - start, StringComparer.Ordinal);
    }

    /// <summary>Reads the package ID from a package manifest.</summary>
    /// <param name="package">The package path.</param>
    /// <param name="fileName">The package file name used in errors.</param>
    /// <returns>The package ID.</returns>
    /// <exception cref="ScriptException">Thrown when the package has no single, identified manifest.</exception>
    private static string ReadPackageId(string package, string fileName)
    {
        using var archive = ZipFile.OpenRead(package);
        ZipArchiveEntry? manifest = null;
        foreach (var entry in archive.Entries)
        {
            if (!entry.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            manifest = manifest is null ? entry : throw new ScriptException($"{fileName} contains more than one nuspec file");
        }

        if (manifest is null)
        {
            throw new ScriptException($"{fileName} contains no nuspec file");
        }

        using var stream = manifest.Open();
        foreach (var element in XDocument.Load(stream).Descendants())
        {
            if (element.Name.LocalName == "id" && element.Parent?.Name.LocalName == "metadata" && element.Value.Length > 0)
            {
                return element.Value;
            }
        }

        throw new ScriptException($"{fileName} has no package ID");
    }
}
