// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Owns an empty directory that is deleted with its content.</summary>
internal sealed class TemporaryDirectory : IDisposable
{
    /// <summary>Gets the path of the directory.</summary>
    internal string FullPath { get; } = Directory.CreateTempSubdirectory("mqttnet-rx-server-").FullName;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Directory.Delete(FullPath, true);

    /// <summary>Gets the path of an entry in the directory.</summary>
    /// <param name="segments">The path segments below the directory.</param>
    /// <returns>The path.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal string GetPath(params ReadOnlySpan<string> segments) => Path.Combine([FullPath, .. segments]);
}
