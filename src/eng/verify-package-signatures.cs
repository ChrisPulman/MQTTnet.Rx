#!/usr/bin/env dotnet
// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Checks the Authenticode signature of every DLL and EXE inside the NuGet packages of a directory:
//   dotnet run src/eng/verify-package-signatures.cs -- --package-directory <directory> --fingerprint <SHA-256 of the certificate>
// "dotnet nuget verify" checks only the signature of the package around these files.
// Accepts signatures without a timestamp, for tests with a throw-away certificate:
//   ... --require-timestamp false
#:package System.Security.Cryptography.Pkcs
#:include shared/AuthenticodeImage.cs
#:include shared/PackageSignatures.cs
#:include shared/ScriptException.cs
#:include shared/ScriptOptions.cs

using MQTTnet.Rx.Engineering;

return await ScriptException.GuardAsync(() =>
{
    var options = ScriptOptions.Parse(args, "package-directory", "fingerprint", "require-timestamp");
    if (!bool.TryParse(options.Get("require-timestamp", bool.TrueString), out var requireTimestamp))
    {
        throw new ScriptException("Option '--require-timestamp' must be true or false.");
    }

    var directory = Path.GetFullPath(options.Require("package-directory"));
    return PackageSignatures.VerifyAsync(directory, options.Require("fingerprint"), requireTimestamp, Console.Out);
});
