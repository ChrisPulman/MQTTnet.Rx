// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Platform.Storage;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Views;

/// <summary>Saves and loads connection settings.</summary>
internal sealed partial class ProfileSection : UserControl
{
    /// <summary>The file type of exported profiles.</summary>
    private static readonly FilePickerFileType ProfileFile = new("Connection profiles") { Patterns = ["*.json"], MimeTypes = ["application/json"] };

    /// <summary>Initializes a new instance of the <see cref="ProfileSection"/> class.</summary>
    public ProfileSection()
    {
        InitializeComponent();
        GetStorage = () => TopLevel.GetTopLevel(this)!.StorageProvider;
    }

    /// <summary>Gets or sets the function that finds the file dialogs of the window.</summary>
    internal Func<IStorageProvider> GetStorage { get; set; }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.Profiles.PickFile = PickFileAsync;
        }
    }

    /// <summary>Asks the user for a file.</summary>
    /// <param name="suggestedName">The suggested name of a new file, or null to open one.</param>
    /// <returns>The path, or null when the user cancelled.</returns>
    private async Task<string?> PickFileAsync(string? suggestedName)
    {
        var storage = GetStorage();
        if (suggestedName is not null)
        {
            const string title = "Export connection profile";
            var target = await storage.SaveFilePickerAsync(new() { Title = title, SuggestedFileName = suggestedName, DefaultExtension = "json", FileTypeChoices = [ProfileFile] });
            return target?.TryGetLocalPath();
        }

        var files = await storage.OpenFilePickerAsync(new() { Title = "Import connection profiles", FileTypeFilter = [ProfileFile] });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }
}
