// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace MQTTnet.Rx.Engineering;

/// <summary>Runs child processes for the engineering scripts.</summary>
internal static class ScriptProcess
{
    /// <summary>Runs a process that shares this console and requires it to succeed.</summary>
    /// <param name="fileName">The executable name or path.</param>
    /// <param name="arguments">The unescaped arguments.</param>
    /// <returns>A task that completes when the process has succeeded.</returns>
    /// <exception cref="ScriptException">Thrown when the process returns a failure exit code.</exception>
    internal static async Task RunAsync(string fileName, params string[] arguments)
    {
        using var process = Start(fileName, arguments, captureOutput: false);
        await process.WaitForExitAsync().ConfigureAwait(false);
        ThrowOnFailure(process, fileName, arguments);
    }

    /// <summary>Runs a process and returns its standard output.</summary>
    /// <param name="fileName">The executable name or path.</param>
    /// <param name="arguments">The unescaped arguments.</param>
    /// <returns>The trimmed standard output.</returns>
    /// <exception cref="ScriptException">Thrown when the process returns a failure exit code.</exception>
    internal static async Task<string> CaptureAsync(string fileName, params string[] arguments)
    {
        using var process = Start(fileName, arguments, captureOutput: true);
        var output = await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
        await process.WaitForExitAsync().ConfigureAwait(false);
        ThrowOnFailure(process, fileName, arguments);
        return output.Trim();
    }

    /// <summary>Starts a child process.</summary>
    /// <param name="fileName">The executable name or path.</param>
    /// <param name="arguments">The unescaped arguments.</param>
    /// <param name="captureOutput">Whether standard output is redirected.</param>
    /// <returns>The started process.</returns>
    /// <exception cref="ScriptException">Thrown when the operating system does not start the process.</exception>
    private static Process Start(string fileName, string[] arguments, bool captureOutput) =>
        Process.Start(new ProcessStartInfo(fileName, arguments) { RedirectStandardOutput = captureOutput })
        ?? throw new ScriptException($"Could not start '{fileName}'.");

    /// <summary>Requires a successful exit code.</summary>
    /// <param name="process">The exited process.</param>
    /// <param name="fileName">The executable name or path.</param>
    /// <param name="arguments">The unescaped arguments.</param>
    /// <exception cref="ScriptException">Thrown when the process returned a failure exit code.</exception>
    private static void ThrowOnFailure(Process process, string fileName, string[] arguments)
    {
        if (process.ExitCode != 0)
        {
            throw new ScriptException($"'{fileName} {string.Join(' ', arguments)}' failed with exit code {process.ExitCode}.");
        }
    }
}
