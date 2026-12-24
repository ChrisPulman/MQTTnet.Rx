// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Lets the user choose a file.</summary>
internal interface IFilePicker
{
    /// <summary>Asks for an existing file.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="type">The accepted files.</param>
    /// <returns>The file, or null when the user cancelled the dialog.</returns>
    Task<PickedFile?> PickToOpenAsync(string title, PickedFileType type);

    /// <summary>Asks for a file to write.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="suggestedName">The file name without extension offered to the user.</param>
    /// <param name="type">The type of the new file.</param>
    /// <returns>The file, or null when the user cancelled the dialog.</returns>
    Task<PickedFile?> PickToSaveAsync(string title, string suggestedName, PickedFileType type);
}
