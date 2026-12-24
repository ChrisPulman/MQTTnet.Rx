// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Tells whether JSON serialization may use reflection.</summary>
internal static class JsonReflection
{
    /// <summary>Gets a value indicating whether <see cref="JsonSerializer"/> may use reflection.</summary>
    /// <remarks>
    /// Trimming and Native AOT compilation replace this property with <see langword="false"/>, which removes the code that it guards.
    /// </remarks>
    [FeatureSwitchDefinition("System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault")]
    [FeatureGuard(typeof(RequiresUnreferencedCodeAttribute))]
    [FeatureGuard(typeof(RequiresDynamicCodeAttribute))]
    internal static bool IsSupported { get; } = JsonSerializer.IsReflectionEnabledByDefault;
}
