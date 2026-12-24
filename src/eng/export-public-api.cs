#!/usr/bin/env dotnet
// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Rewrites the public API reference in README.md from the library sources:
//   dotnet run src/eng/export-public-api.cs
// Writes the same reference to another Markdown file that contains both markers:
//   dotnet run src/eng/export-public-api.cs -- --document <file>
// Reads the libraries of another checkout:
//   dotnet run src/eng/export-public-api.cs -- --source-directory <directory> --document <file>
#:package Microsoft.CodeAnalysis.CSharp
#:include shared/PublicApiDocument.cs
#:include shared/PublicApiFormatter.cs
#:include shared/PublicApiReader.cs
#:include shared/PublicApiType.cs
#:include shared/ScriptException.cs
#:include shared/ScriptOptions.cs

using MQTTnet.Rx.Engineering;

return await ScriptException.GuardAsync(() =>
{
    var options = ScriptOptions.Parse(args, "source-directory", "document");
    var sourceDirectory = Path.GetFullPath(options.Get("source-directory", ScriptOptions.SourceDirectory));
    var document = options.Get("document", Path.Combine(sourceDirectory, "..", "README.md"));
    return PublicApiDocument.UpdateAsync(sourceDirectory, Path.GetFullPath(document), Console.Out);
});
