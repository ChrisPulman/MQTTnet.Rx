// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Answers file dialogs without a window.</summary>
/// <param name="path">The chosen file, or null when the user cancels.</param>
internal sealed class FakeFilePicker(string? path) : IFilePicker
{
    /// <summary>Gets the suggested names of the save dialogs.</summary>
    internal List<string> Suggestions { get; } = [];

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task<PickedFile?> PickToOpenAsync(string title, PickedFileType type) =>
        Task.FromResult(path is null ? null : new PickedFile(Path.GetFileName(path), () => Task.FromResult<Stream>(File.OpenRead(path))));

    /// <inheritdoc/>
    public Task<PickedFile?> PickToSaveAsync(string title, string suggestedName, PickedFileType type)
    {
        Suggestions.Add($"{suggestedName}.{type.Extension}");
        return Task.FromResult(path is null ? null : new PickedFile(Path.GetFileName(path), () => Task.FromResult<Stream>(File.Create(path))));
    }
}
