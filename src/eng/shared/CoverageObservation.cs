// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Xml.Linq;

namespace MQTTnet.Rx.Engineering;

/// <summary>Holds one module's measurements from one Cobertura report.</summary>
internal sealed class CoverageObservation
{
    /// <summary>Stores the file extension that some collectors append to module names.</summary>
    private const string AssemblyExtension = ".dll";

    /// <summary>Stores the Cobertura attribute that holds branch conditions.</summary>
    private const string ConditionCoverage = "condition-coverage";

    /// <summary>Stores the uncovered source lines.</summary>
    private readonly HashSet<string> _missedLines = [with(StringComparer.Ordinal)];

    /// <summary>Stores the partially covered branch lines.</summary>
    private readonly HashSet<string> _missedBranches = [with(StringComparer.Ordinal)];

    /// <summary>Stores the report path.</summary>
    private readonly string _report;

    /// <summary>Stores the aggregate line rate.</summary>
    private readonly decimal _lineRate;

    /// <summary>Stores the aggregate branch rate.</summary>
    private readonly decimal _branchRate;

    /// <summary>Initializes a new instance of the <see cref="CoverageObservation"/> class.</summary>
    /// <param name="report">The report path.</param>
    /// <param name="package">The Cobertura package element.</param>
    private CoverageObservation(string report, XElement package)
    {
        var name = Read(package, "name");
        Module = name.EndsWith(AssemblyExtension, StringComparison.OrdinalIgnoreCase) ? name[..^AssemblyExtension.Length] : name;
        _report = report;
        _lineRate = ReadRate(package, "line-rate");
        _branchRate = ReadRate(package, "branch-rate");

        // Check individual entries as well: rounded aggregate rates can conceal misses.
        foreach (var type in package.Elements("classes").Elements("class"))
        {
            var file = Path.GetFileName(Read(type, "filename").Replace('\\', '/'));
            foreach (var line in type.Elements("lines").Elements("line"))
            {
                AddLine(file, line);
            }
        }
    }

    /// <summary>Gets the assembly name.</summary>
    internal string Module { get; }

    /// <summary>Gets whether every line and branch was covered.</summary>
    internal bool IsComplete => _lineRate >= 1 && _branchRate >= 1 && _missedLines.Count == 0 && _missedBranches.Count == 0;

    /// <summary>Reads every module measurement from a report.</summary>
    /// <param name="report">The report path.</param>
    /// <returns>One measurement for each module.</returns>
    internal static IEnumerable<CoverageObservation> ReadReport(string report)
    {
        foreach (var package in XDocument.Load(report).Descendants("package"))
        {
            yield return new(report, package);
        }
    }

    /// <summary>Describes incomplete coverage, including the uncovered source locations.</summary>
    /// <returns>The failure description.</returns>
    internal string DescribeFailure() =>
        $"{Module} is below 100% in '{_report}': line={_lineRate}, branch={_branchRate}, "
        + $"missed lines={_missedLines.Count}, missed branch lines={_missedBranches.Count}"
        + DescribeLocations("lines", _missedLines)
        + DescribeLocations("branches", _missedBranches);

    /// <summary>Lists uncovered source locations beneath a failure.</summary>
    /// <param name="kind">The kind of coverage entry.</param>
    /// <param name="locations">The uncovered locations.</param>
    /// <returns>The indented location list, or an empty string.</returns>
    private static string DescribeLocations(string kind, HashSet<string> locations) =>
        locations.Count == 0 ? string.Empty : $"{Environment.NewLine}  uncovered {kind}: {string.Join(", ", locations)}";

    /// <summary>Reads an optional attribute.</summary>
    /// <param name="element">The element that owns the attribute.</param>
    /// <param name="attribute">The attribute name.</param>
    /// <returns>The attribute value, or an empty string.</returns>
    private static string Read(XElement element, string attribute) => (string?)element.Attribute(attribute) ?? string.Empty;

    /// <summary>Reads an aggregate coverage rate.</summary>
    /// <param name="package">The Cobertura package element.</param>
    /// <param name="attribute">The rate attribute.</param>
    /// <returns>The rate between zero and one; zero when it is missing or malformed.</returns>
    private static decimal ReadRate(XElement package, string attribute) =>
        decimal.TryParse(Read(package, attribute), NumberStyles.Float, CultureInfo.InvariantCulture, out var rate) ? rate : 0;

    /// <summary>Records an uncovered line or branch.</summary>
    /// <param name="file">The source file name.</param>
    /// <param name="line">The Cobertura line element.</param>
    private void AddLine(string file, XElement line)
    {
        var location = $"{file}:{Read(line, "number")}";
        if (Read(line, "hits") == "0")
        {
            _ = _missedLines.Add(location);
        }

        var conditions = Read(line, ConditionCoverage);
        if (string.Equals(Read(line, "branch"), "true", StringComparison.OrdinalIgnoreCase)
            && !conditions.StartsWith("100%", StringComparison.Ordinal))
        {
            _ = _missedBranches.Add($"{location} {conditions}");
        }
    }
}
