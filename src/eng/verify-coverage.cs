#!/usr/bin/env dotnet
// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Requires 100% line and branch coverage for every production assembly:
//   dotnet run src/eng/verify-coverage.cs -- [--results-directory <directory>]
#:include shared/CoverageGate.cs
#:include shared/CoverageModule.cs
#:include shared/CoverageObservation.cs
#:include shared/ScriptException.cs
#:include shared/ScriptOptions.cs

using MQTTnet.Rx.Engineering;

return await ScriptException.GuardAsync(() =>
{
    var options = ScriptOptions.Parse(args, "results-directory");
    var source = ScriptOptions.SourceDirectory;
    return CoverageGate.VerifyAsync(source, Path.GetFullPath(options.Get("results-directory", Path.Combine(source, "TestResults"))), Console.Out);
});
