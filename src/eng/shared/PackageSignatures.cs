// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Formats.Asn1;
using System.IO.Compression;
using System.Security.Cryptography;

namespace MQTTnet.Rx.Engineering;

/// <summary>Checks that every DLL and EXE file inside NuGet packages is signed by one certificate.</summary>
internal static class PackageSignatures
{
    /// <summary>Checks every package of a directory.</summary>
    /// <param name="packageDirectory">The directory that contains the packages.</param>
    /// <param name="fingerprint">The SHA-256 fingerprint of the expected certificate.</param>
    /// <param name="requireTimestamp">Whether each signature needs a valid timestamp.</param>
    /// <param name="output">Receives the number of verified files of each package.</param>
    /// <returns>A task that completes when every file has been verified.</returns>
    /// <exception cref="ScriptException">Thrown when a package is missing or damaged, or a file has no valid signature.</exception>
    internal static async Task VerifyAsync(string packageDirectory, string fingerprint, bool requireTimestamp, TextWriter output)
    {
        if (!IsFingerprint(fingerprint))
        {
            throw new ScriptException("The fingerprint must have 64 hexadecimal digits.");
        }

        var packages = Directory.Exists(packageDirectory) ? Directory.GetFiles(packageDirectory, "*.nupkg") : [];
        if (packages.Length == 0)
        {
            throw new ScriptException($"No NuGet packages found in '{packageDirectory}'.");
        }

        Array.Sort(packages, StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var package in packages)
        {
            var name = Path.GetFileName(package);
            try
            {
                var (valid, found) = await VerifyPackageAsync(package, name, fingerprint, requireTimestamp, errors).ConfigureAwait(false);
                await output.WriteLineAsync($"{name}: {valid} of {found} DLL and EXE files have a valid signature").ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or OverflowException)
            {
                errors.Add($"{name}: {exception.Message}");
            }
        }

        if (errors.Count > 0)
        {
            throw new ScriptException(string.Join(Environment.NewLine, errors));
        }
    }

    /// <summary>Checks whether text is a SHA-256 fingerprint.</summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text has 64 hexadecimal digits.</returns>
    private static bool IsFingerprint(string text)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        return Convert.FromHexString(text, hash, out _, out var length) == OperationStatus.Done && length == hash.Length;
    }

    /// <summary>Checks the files of one package.</summary>
    /// <param name="package">The package path.</param>
    /// <param name="name">The package file name used in errors.</param>
    /// <param name="fingerprint">The SHA-256 fingerprint of the expected certificate.</param>
    /// <param name="requireTimestamp">Whether each signature needs a valid timestamp.</param>
    /// <param name="errors">The error list to extend.</param>
    /// <returns>The number of files with a valid signature, and the number of all DLL and EXE files.</returns>
    private static async Task<(int Valid, int Found)> VerifyPackageAsync(
        string package,
        string name,
        string fingerprint,
        bool requireTimestamp,
        List<string> errors)
    {
        await using var archive = await ZipFile.OpenReadAsync(package).ConfigureAwait(false);
        var found = 0;
        var valid = 0;
        foreach (var entry in archive.Entries)
        {
            if (!entry.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && !entry.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            found++;
            var image = new byte[entry.Length];
            await using (var content = await entry.OpenAsync().ConfigureAwait(false))
            {
                await content.ReadExactlyAsync(image).ConfigureAwait(false);
            }

            try
            {
                AuthenticodeImage.Verify(image, fingerprint, requireTimestamp);
                valid++;
            }
            catch (Exception exception)
                when (exception is ScriptException or CryptographicException or BadImageFormatException or AsnContentException)
            {
                errors.Add($"{name}: {entry.FullName}: {exception.Message}");
            }
        }

        if (found == 0)
        {
            errors.Add($"{name}: the package contains no DLL or EXE file");
        }

        return (valid, found);
    }
}
