// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.CodeCoverage.Core;
using Microsoft.CodeCoverage.Core.Reports.Coverage;

namespace MQTTnet.Rx.Engineering;

/// <summary>Converts a binary coverage report into Cobertura with XML-safe metadata labels.</summary>
/// <remarks>
/// Avalonia emits legal CLI names containing U+0001. XML 1.0 cannot represent these, even as character
/// references. Only display labels are encoded; every measurement and generated function is retained.
/// </remarks>
internal static partial class CoverageExporter
{
    /// <summary>Exports one binary report.</summary>
    /// <param name="coverageFile">The binary coverage report.</param>
    /// <param name="outputFile">The Cobertura report to create.</param>
    /// <param name="output">Receives the export summary.</param>
    /// <returns>A task that completes when the report has been written.</returns>
    /// <exception cref="ScriptException">Thrown when the binary report contains no modules.</exception>
    internal static async Task ExportAsync(string coverageFile, string outputFile, TextWriter output)
    {
        var configuration = new CoverageFileConfiguration { ReadModules = true, ReadSkippedModules = true, ReadSkippedFunctions = true, ReadSnapshotsData = true };
        var utility = new CoverageFileUtilityV2(configuration);
        var report = await utility.ReadCoverageFileAsync(Path.GetFullPath(coverageFile), CancellationToken.None).ConfigureAwait(false);
        var hasModules = false;
        foreach (var module in report.Modules)
        {
            hasModules = true;
            foreach (var function in module.Functions)
            {
                function.Name = ToXmlSafeLabel(function.Name);
                function.NamespaceName = ToXmlSafeLabel(function.NamespaceName);
                function.TypeName = ToXmlSafeLabel(function.TypeName);
            }

            foreach (var function in module.SkippedFunctions)
            {
                function.Name = ToXmlSafeLabel(function.Name);
                function.TypeName = ToXmlSafeLabel(function.TypeName);
            }
        }

        if (!hasModules)
        {
            throw new ScriptException($"No coverage modules were read from '{coverageFile}'.");
        }

        // An XML intermediate lets the collector's public Cobertura exporter consume the safe labels.
        var destination = Path.GetFullPath(outputFile);
        var intermediate = Path.ChangeExtension(destination, "coverage.xml");
        utility.WriteXmlCoverageFile(intermediate, new XmlFileData { Modules = report.Modules, SkippedModules = report.SkippedModules });
        _ = await utility.MergeCoverageFilesAsync(destination, [intermediate], CoverageMergeOperation.MergeToCobertura, CancellationToken.None).ConfigureAwait(false);
        await output.WriteLineAsync($"Exported complete Cobertura report with XML-safe metadata labels. Original: {coverageFile}").ConfigureAwait(false);
    }

    /// <summary>Encodes a label only when XML could not round-trip it.</summary>
    /// <param name="value">The metadata label.</param>
    /// <returns>The original or reversibly encoded label.</returns>
    [return: NotNullIfNotNull(nameof(value))]
    private static string? ToXmlSafeLabel(string? value) =>
        value is not null && (ContainsInvalidCharacter(value) || EncodedCharacter().IsMatch(value))
            ? XmlConvert.EncodeLocalName(value)
            : value;

    /// <summary>Determines whether XML 1.0 forbids any character in a label.</summary>
    /// <param name="value">The metadata label.</param>
    /// <returns><see langword="true"/> when the label needs encoding.</returns>
    private static bool ContainsInvalidCharacter(string value)
    {
        foreach (var character in value)
        {
            if (!XmlConvert.IsXmlChar(character))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Matches existing <c>_xHHHH_</c> sequences, which are escaped so decoding cannot collide with them.</summary>
    /// <returns>The generated expression.</returns>
    [GeneratedRegex("_x[0-9a-fA-F]{4,8}_")]
    private static partial Regex EncodedCharacter();
}
