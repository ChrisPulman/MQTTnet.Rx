// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;

namespace MQTTnet.Rx.Engineering;

/// <summary>Runs compiled test modules with coverage across their target frameworks.</summary>
/// <param name="host">The dotnet host that can see every required runtime.</param>
/// <param name="configuration">The build configuration to test.</param>
/// <param name="resultsDirectory">The directory that receives fresh results.</param>
/// <param name="output">Receives progress messages.</param>
internal sealed class CoverageRunner(string host, string configuration, string resultsDirectory, TextWriter output)
{
    /// <summary>Stores the binary coverage format used when XML cannot represent the module's metadata names.</summary>
    private const string BinaryFormat = "coverage";

    /// <summary>Stores the test configuration file name.</summary>
    private const string TestConfiguration = "testconfig.json";

    /// <summary>Runs every test project below the source directory.</summary>
    /// <param name="sourceDirectory">The directory that contains the projects.</param>
    /// <returns>A task that completes when all modules have passed.</returns>
    /// <exception cref="ScriptException">Thrown when no test project exists or a module fails.</exception>
    internal async Task RunAsync(string sourceDirectory)
    {
        var modules = 0;
        foreach (var directory in Directory.GetDirectories(sourceDirectory, "*.Tests"))
        {
            var project = Path.Combine(directory, $"{Path.GetFileName(directory)}.csproj");
            if (!File.Exists(project))
            {
                continue;
            }

            var local = Path.Combine(directory, TestConfiguration);
            var settings = File.Exists(local) ? local : Path.Combine(sourceDirectory, TestConfiguration);
            foreach (var framework in await GetFrameworksAsync(project).ConfigureAwait(false))
            {
                if (framework.Contains("-windows", StringComparison.OrdinalIgnoreCase) && !OperatingSystem.IsWindows())
                {
                    await output.WriteLineAsync($"Skipping {Path.GetFileName(directory)} ({framework}): it only runs on Windows").ConfigureAwait(false);
                    continue;
                }

                await RunModuleAsync(project, framework, settings).ConfigureAwait(false);
                modules++;
            }
        }

        if (modules == 0)
        {
            throw new ScriptException($"No test modules were run under '{sourceDirectory}'.");
        }
    }

    /// <summary>Evaluates a test project's target frameworks.</summary>
    /// <param name="project">The test project path.</param>
    /// <returns>The target frameworks.</returns>
    /// <exception cref="ScriptException">Thrown when the project has no target framework.</exception>
    private async Task<string[]> GetFrameworksAsync(string project)
    {
        var json = await ScriptProcess.CaptureAsync(host, "msbuild", project, "-nologo", "-getProperty:TargetFrameworks,TargetFramework").ConfigureAwait(false);
        using var document = JsonDocument.Parse(json);
        var properties = document.RootElement.GetProperty("Properties");
        var multiple = properties.GetProperty("TargetFrameworks").GetString();
        var frameworks = (string.IsNullOrEmpty(multiple) ? properties.GetProperty("TargetFramework").GetString() : multiple)?
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return frameworks is { Length: > 0 }
            ? frameworks
            : throw new ScriptException($"No target framework was evaluated for '{project}'.");
    }

    /// <summary>Runs one test module and exports its report when needed.</summary>
    /// <param name="project">The test project path.</param>
    /// <param name="framework">The target framework.</param>
    /// <param name="settings">The test configuration file.</param>
    /// <returns>A task that completes when the module has passed.</returns>
    /// <exception cref="ScriptException">Thrown when the module is missing, stale, or fails.</exception>
    private async Task RunModuleAsync(string project, string framework, string settings)
    {
        var name = Path.GetFileNameWithoutExtension(project);
        var module = await ScriptProcess.CaptureAsync(
            host,
            "msbuild",
            project,
            "-nologo",
            "-getProperty:TargetPath",
            $"-p:TargetFramework={framework}",
            $"-p:Configuration={configuration}").ConfigureAwait(false);
        if (!File.Exists(module))
        {
            throw new ScriptException($"Build '{project}' for '{framework}' ({configuration}) before running coverage.");
        }

        var results = Path.Combine(resultsDirectory, name, framework);
        if (Directory.Exists(results))
        {
            throw new ScriptException($"Results already exist in '{results}'. Use a fresh results directory to avoid stale coverage.");
        }

        await output.WriteLineAsync($"Running {name} ({framework})").ConfigureAwait(false);

        // The Toolkit's Avalonia-generated CLI names need XML-safe labels, so collect its binary report and export it.
        var format = name.Contains("Toolkit", StringComparison.Ordinal) ? BinaryFormat : "cobertura";
        await ScriptProcess.RunAsync(
            host,
            "exec",
            module,
            "--config-file",
            settings,
            "--coverage",
            "--coverage-output-format",
            format,
            "--results-directory",
            results,
            "--output",
            "Minimal",
            "--progress",
            "off").ConfigureAwait(false);
        if (format != BinaryFormat)
        {
            return;
        }

        var reports = Directory.GetFiles(results, $"*.{BinaryFormat}");
        if (reports.Length != 1)
        {
            throw new ScriptException($"Expected one binary coverage report in '{results}'; found {reports.Length}.");
        }

        await CoverageExporter.ExportAsync(reports[0], Path.Combine(results, "coverage.cobertura.xml"), output).ConfigureAwait(false);
    }
}
