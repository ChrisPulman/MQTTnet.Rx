// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Runs a separate copy of a bridge library with the JSON settings of a trimmed application.</summary>
/// <remarks>The JSON switch is process-wide while the copy runs, so tests that use this type must run alone.</remarks>
public static class ReflectionFreeLibrary
{
    /// <summary>The runtime switch that trimmed applications turn off.</summary>
    private const string SwitchName = "System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault";

    /// <summary>Loads a library copy without reflection-based JSON and runs an operation on it.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="library">The bridge library to load again.</param>
    /// <param name="operation">Uses the library copy.</param>
    /// <returns>The result of the operation.</returns>
    public static async Task<T> RunAsync<T>(Assembly library, Func<Assembly, Task<T>> operation)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(operation);
        var enabled = JsonSerializer.IsReflectionEnabledByDefault;
        AppContext.SetSwitch(SwitchName, false);
        try
        {
            return await operation(new IsolatedLibraryContext().LoadFromAssemblyPath(library.Location)).ConfigureAwait(false);
        }
        finally
        {
            AppContext.SetSwitch(SwitchName, enabled);
        }
    }

    /// <summary>Loads separate copies of the bridge library and of the JSON serializer.</summary>
    private sealed class IsolatedLibraryContext() : AssemblyLoadContext(nameof(IsolatedLibraryContext))
    {
        /// <inheritdoc/>
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var serializer = typeof(JsonSerializer).Assembly;
            return assemblyName.Name == serializer.GetName().Name ? LoadFromAssemblyPath(serializer.Location) : null;
        }
    }
}
