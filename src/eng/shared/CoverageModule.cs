// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Xml.Linq;

namespace MQTTnet.Rx.Engineering;

/// <summary>Describes one production assembly that the coverage gate must observe.</summary>
/// <param name="AssemblyName">The assembly name used in coverage reports.</param>
/// <param name="RunsOnThisHost">Whether the current operating system can run the assembly's target frameworks.</param>
internal sealed record CoverageModule(string AssemblyName, bool RunsOnThisHost)
{
    /// <summary>Discovers production projects, so adding one cannot silently bypass the gate.</summary>
    /// <param name="sourceDirectory">The directory that contains the projects.</param>
    /// <returns>The production modules, ordered by name.</returns>
    /// <exception cref="ScriptException">Thrown when no production project exists.</exception>
    internal static List<CoverageModule> Discover(string sourceDirectory)
    {
        var modules = new List<CoverageModule>();
        foreach (var directory in Directory.GetDirectories(sourceDirectory, "MQTTnet.Rx.*"))
        {
            var name = Path.GetFileName(directory);
            var projectPath = Path.Combine(directory, $"{name}.csproj");
            if (File.Exists(projectPath) && !IsTestOrSample(name))
            {
                modules.Add(Read(name, projectPath));
            }
        }

        if (modules.Count == 0)
        {
            throw new ScriptException($"No production projects were found under '{sourceDirectory}'.");
        }

        modules.Sort(static (left, right) => string.CompareOrdinal(left.AssemblyName, right.AssemblyName));
        return modules;
    }

    /// <summary>Determines whether a project only exists to exercise the production assemblies.</summary>
    /// <param name="projectName">The project name.</param>
    /// <returns><see langword="true"/> for test and sample projects.</returns>
    private static bool IsTestOrSample(string projectName) =>
        projectName.EndsWith("Tests", StringComparison.Ordinal) || projectName.EndsWith("TestApp", StringComparison.Ordinal);

    /// <summary>Reads the coverage identity of one project.</summary>
    /// <param name="projectName">The project name.</param>
    /// <param name="projectPath">The project file path.</param>
    /// <returns>The production module.</returns>
    /// <exception cref="ScriptException">Thrown when the assembly name cannot be determined without evaluating the project.</exception>
    private static CoverageModule Read(string projectName, string projectPath)
    {
        var assemblyName = projectName;
        var requiresWindows = false;
        foreach (var property in XDocument.Load(projectPath).Descendants("PropertyGroup").Elements())
        {
            switch (property.Name.LocalName)
            {
                case "AssemblyName" when property.Value.Contains("$(", StringComparison.Ordinal):
                {
                    throw new ScriptException($"Cannot determine the production assembly name from '{projectPath}'.");
                }

                case "AssemblyName":
                {
                    assemblyName = property.Value;
                    break;
                }

                case "TargetFrameworks":
                {
                    requiresWindows = property.Value.Contains("WindowsTargetFrameworks", StringComparison.Ordinal);
                    break;
                }
            }
        }

        return new(assemblyName, !requiresWindows || OperatingSystem.IsWindows());
    }
}
