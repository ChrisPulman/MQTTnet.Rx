#!/usr/bin/env dotnet
// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Runs the NUKE build pipeline:
//   dotnet run build.cs -- [targets] [--configuration Release]
#:include src/eng/shared/ScriptException.cs
#:include src/eng/shared/ScriptProcess.cs

using MQTTnet.Rx.Engineering;

return await ScriptException.GuardAsync(async () =>
{
    var root = AppContext.GetData("EntryPointFileDirectoryPath") as string
        ?? throw new ScriptException("Run this script with 'dotnet run build.cs'.");
    var host = Environment.GetEnvironmentVariable("DOTNET_EXE") ?? "dotnet";
    var project = Path.Combine(root, "build", "_build.csproj");

    // A private build server keeps the pipeline assembly unlocked, so consecutive runs can rebuild it.
    await ScriptProcess.RunAsync(host, "build", project, "-nodeReuse:false", "-p:UseSharedCompilation=false", "-nologo", "-clp:NoSummary", "--verbosity", "quiet").ConfigureAwait(false);
    await ScriptProcess.RunAsync(host, ["run", "--project", project, "--no-build", "--", .. args]).ConfigureAwait(false);
});
