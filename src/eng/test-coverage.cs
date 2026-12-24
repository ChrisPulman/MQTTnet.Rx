#!/usr/bin/env dotnet
// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Runs every built test module with coverage, then requires 100% line and branch coverage:
//   dotnet run src/eng/test-coverage.cs -- [--configuration Release] [--results-directory <fresh directory>] [--dotnet-host <path>]
#:package Microsoft.Testing.Extensions.CodeCoverage
#:include shared/CoverageExporter.cs
#:include shared/CoverageGate.cs
#:include shared/CoverageModule.cs
#:include shared/CoverageObservation.cs
#:include shared/CoverageRunner.cs
#:include shared/ScriptException.cs
#:include shared/ScriptOptions.cs
#:include shared/ScriptProcess.cs

using MQTTnet.Rx.Engineering;

return await ScriptException.GuardAsync(async () =>
{
    var options = ScriptOptions.Parse(args, "configuration", "results-directory", "dotnet-host");
    var source = ScriptOptions.SourceDirectory;
    var results = Path.GetFullPath(options.Get("results-directory", Path.Combine(source, "TestResults")));
    var runner = new CoverageRunner(options.Get("dotnet-host", "dotnet"), options.Get("configuration", "Release"), results, Console.Out);
    await runner.RunAsync(source).ConfigureAwait(false);
    await CoverageGate.VerifyAsync(source, results, Console.Out).ConfigureAwait(false);
});
