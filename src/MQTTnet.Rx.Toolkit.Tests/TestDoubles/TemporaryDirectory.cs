// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>A directory path that is deleted after a test. The tested code creates the directory.</summary>
internal sealed class TemporaryDirectory : IDisposable
{
    /// <summary>Gets the directory path.</summary>
    internal string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"mqtt-toolkit-{Guid.NewGuid():N}");

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, true);
        }
    }

    /// <summary>Creates the directory and gets the path of a file in it.</summary>
    /// <param name="name">The file name.</param>
    /// <returns>The file path.</returns>
    internal string CreateFilePath(string name)
    {
        _ = Directory.CreateDirectory(Path);
        return System.IO.Path.Combine(Path, name);
    }
}
