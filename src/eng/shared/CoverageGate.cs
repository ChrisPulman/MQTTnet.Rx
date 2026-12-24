// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace MQTTnet.Rx.Engineering;

/// <summary>Requires complete line and branch coverage for every production assembly.</summary>
internal static class CoverageGate
{
    /// <summary>Checks every report below a results directory.</summary>
    /// <param name="sourceDirectory">The directory that contains the projects.</param>
    /// <param name="resultsDirectory">The directory that contains the Cobertura reports.</param>
    /// <param name="output">Receives the verification summary.</param>
    /// <returns>A task that completes when every production module has been verified.</returns>
    /// <exception cref="ScriptException">Thrown when a module is missing or is not completely covered.</exception>
    internal static async Task VerifyAsync(string sourceDirectory, string resultsDirectory, TextWriter output)
    {
        var observations = ReadObservations(resultsDirectory);
        var modules = CoverageModule.Discover(sourceDirectory);
        var failures = new List<string>();
        var verified = 0;
        foreach (var (assemblyName, runsOnThisHost) in modules)
        {
            if (!runsOnThisHost)
            {
                await output.WriteLineAsync($"{assemblyName}: NOT VERIFIED, its target frameworks only run on Windows").ConfigureAwait(false);
                continue;
            }

            verified++;
            if (!observations.TryGetValue(assemblyName, out var found))
            {
                failures.Add($"Missing coverage module: {assemblyName}");
                continue;
            }

            var incomplete = found.FindAll(static item => !item.IsComplete);
            failures.AddRange(incomplete.ConvertAll(static item => item.DescribeFailure()));
            if (incomplete.Count == 0)
            {
                await output.WriteLineAsync($"{assemblyName}: 100% line / 100% branch").ConfigureAwait(false);
            }
        }

        if (failures.Count > 0)
        {
            throw new ScriptException(
                $"Coverage verification failed with {failures.Count} error(s):{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
        }

        await output.WriteLineAsync($"Coverage verification passed for {verified} of {modules.Count} production modules.").ConfigureAwait(false);
    }

    /// <summary>Reads all module measurements below a results directory.</summary>
    /// <param name="resultsDirectory">The directory that contains the Cobertura reports.</param>
    /// <returns>The measurements by assembly name.</returns>
    /// <exception cref="ScriptException">Thrown when the directory has no reports.</exception>
    private static Dictionary<string, List<CoverageObservation>> ReadObservations(string resultsDirectory)
    {
        var observations = new Dictionary<string, List<CoverageObservation>>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(resultsDirectory))
        {
            foreach (var report in Directory.EnumerateFiles(resultsDirectory, "*.cobertura.xml", SearchOption.AllDirectories))
            {
                foreach (var observation in CoverageObservation.ReadReport(report))
                {
                    ref var found = ref CollectionsMarshal.GetValueRefOrAddDefault(observations, observation.Module, out _);
                    (found ??= []).Add(observation);
                }
            }
        }

        return observations.Count > 0
            ? observations
            : throw new ScriptException($"No Cobertura reports were found under '{resultsDirectory}'.");
    }
}
