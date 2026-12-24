#!/usr/bin/env dotnet
// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Validates the identities of the complete MQTTnet.Rx NuGet package family:
//   dotnet run src/eng/verify-package-layout.cs -- --package-directory <directory>
#:include shared/PackageLayout.cs
#:include shared/ScriptException.cs
#:include shared/ScriptOptions.cs

using MQTTnet.Rx.Engineering;

return await ScriptException.GuardAsync(() =>
{
    var options = ScriptOptions.Parse(args, "package-directory");
    return PackageLayout.VerifyAsync(Path.GetFullPath(options.Require("package-directory")), Console.Out);
});
