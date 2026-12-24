#!/usr/bin/env dotnet
// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Converts a binary coverage report to Cobertura:
//   dotnet run src/eng/export-coverage.cs -- --coverage-file <file.coverage> --output-file <file.cobertura.xml>
#:package Microsoft.Testing.Extensions.CodeCoverage
#:include shared/CoverageExporter.cs
#:include shared/ScriptException.cs
#:include shared/ScriptOptions.cs

using MQTTnet.Rx.Engineering;

return await ScriptException.GuardAsync(() =>
{
    var options = ScriptOptions.Parse(args, "coverage-file", "output-file");
    return CoverageExporter.ExportAsync(options.Require("coverage-file"), options.Require("output-file"), Console.Out);
});
