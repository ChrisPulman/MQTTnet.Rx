// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Platform.Storage;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Shows the file dialogs of the operating system.</summary>
/// <param name="getProvider">Gets the dialogs of the current window.</param>
internal sealed class StorageFilePicker(Func<IStorageProvider> getProvider) : IFilePicker
{
    /// <inheritdoc/>
    public async Task<PickedFile?> PickToOpenAsync(string title, PickedFileType type)
    {
        var options = new FilePickerOpenOptions { Title = title, FileTypeFilter = [CreateType(type), FilePickerFileTypes.All] };
        var files = await getProvider().OpenFilePickerAsync(options).ConfigureAwait(true);
        return files is [var file, ..] ? new(file.Name, file.OpenReadAsync) : null;
    }

    /// <inheritdoc/>
    public async Task<PickedFile?> PickToSaveAsync(string title, string suggestedName, PickedFileType type)
    {
        var name = $"{suggestedName}.{type.Extension}";
        var options = new FilePickerSaveOptions { Title = title, SuggestedFileName = name, DefaultExtension = type.Extension, FileTypeChoices = [CreateType(type)] };
        var file = await getProvider().SaveFilePickerAsync(options).ConfigureAwait(true);
        return file is null ? null : new(file.Name, file.OpenWriteAsync);
    }

    /// <summary>Creates the file type of a dialog.</summary>
    /// <param name="type">The file type.</param>
    /// <returns>The dialog type.</returns>
    private static FilePickerFileType CreateType(PickedFileType type) => new(type.Name) { Patterns = [$"*.{type.Extension}"] };
}
