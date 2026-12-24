// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Engineering;

/// <summary>Parses the <c>--name value</c> options accepted by the engineering scripts.</summary>
internal sealed class ScriptOptions
{
    /// <summary>Stores the prefix that marks an option name.</summary>
    private const string OptionPrefix = "--";

    /// <summary>Stores the number of arguments used by one option: its name and its value.</summary>
    private const int ArgumentsPerOption = 2;

    /// <summary>Stores parsed option values by name.</summary>
    private readonly Dictionary<string, string> _values;

    /// <summary>Initializes a new instance of the <see cref="ScriptOptions"/> class.</summary>
    /// <param name="values">The parsed option values.</param>
    private ScriptOptions(Dictionary<string, string> values) => _values = values;

    /// <summary>Gets the repository's <c>src</c> directory.</summary>
    /// <exception cref="ScriptException">Thrown when the script was not started by <c>dotnet run</c>.</exception>
    internal static string SourceDirectory =>
        AppContext.GetData("EntryPointFileDirectoryPath") is string directory
            ? Path.GetFullPath(Path.Combine(directory, ".."))
            : throw new ScriptException("Run this script with 'dotnet run <script>.cs'.");

    /// <summary>Parses command-line arguments and rejects anything the script does not support.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="supported">The supported option names, without their prefix.</param>
    /// <returns>The parsed options.</returns>
    /// <exception cref="ScriptException">Thrown when an argument is unknown, repeated, or has no value.</exception>
    internal static ScriptOptions Parse(string[] args, params string[] supported)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < args.Length; index += ArgumentsPerOption)
        {
            var name = args[index].StartsWith(OptionPrefix, StringComparison.Ordinal)
                ? args[index][OptionPrefix.Length..]
                : string.Empty;
            if (!Array.Exists(supported, item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ScriptException($"Unknown argument '{args[index]}'. Supported options: --{string.Join(", --", supported)}.");
            }

            if (index + 1 >= args.Length || !values.TryAdd(name, args[index + 1]))
            {
                throw new ScriptException($"Option '{args[index]}' needs exactly one value.");
            }
        }

        return new(values);
    }

    /// <summary>Gets an option value or its default.</summary>
    /// <param name="name">The option name.</param>
    /// <param name="defaultValue">The value used when the option was omitted.</param>
    /// <returns>The configured value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal string Get(string name, string defaultValue) => _values.GetValueOrDefault(name, defaultValue);

    /// <summary>Gets a required option value.</summary>
    /// <param name="name">The option name.</param>
    /// <returns>The configured value.</returns>
    /// <exception cref="ScriptException">Thrown when the option was omitted.</exception>
    internal string Require(string name) =>
        _values.TryGetValue(name, out var value) ? value : throw new ScriptException($"Option '--{name}' is required.");
}
