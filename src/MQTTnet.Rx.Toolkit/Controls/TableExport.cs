// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using Avalonia.Platform.Storage;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Writes tables as comma-separated values.</summary>
internal static class TableExport
{
    /// <summary>The first characters with which a spreadsheet starts a formula.</summary>
    private const string FormulaStarts = "=+-@\t\r";

    /// <summary>The characters that need a quoted value.</summary>
    private const string QuotedCharacters = "\",\r\n";

    /// <summary>Asks the user for a file and writes a table to it.</summary>
    /// <param name="storage">Shows the file dialog.</param>
    /// <param name="title">The title of the dialog.</param>
    /// <param name="fileName">The suggested file name without an extension.</param>
    /// <param name="rows">The rows, starting with the column names.</param>
    /// <returns>The name of the written file, or null when the user cancelled.</returns>
    /// <exception cref="InvalidOperationException">This system offers no file dialog.</exception>
    internal static async Task<string?> SaveAsync(IStorageProvider storage, string title, string fileName, IEnumerable<string?[]> rows)
    {
        if (!storage.CanSave)
        {
            throw new InvalidOperationException("This system offers no dialog to save a file.");
        }

        var file = await storage.SaveFilePickerAsync(new()
        {
            Title = title,
            SuggestedFileName = fileName,
            DefaultExtension = "csv",
            FileTypeChoices = [new("Comma-separated values") { Patterns = ["*.csv"], MimeTypes = ["text/csv"] }],
        }).ConfigureAwait(true);
        if (file is null)
        {
            return null;
        }

        var name = file.Name;
        await Task.Run(() => WriteAsync(file, rows)).ConfigureAwait(false);
        return name;
    }

    /// <summary>Writes a table as UTF-8 text with a byte order mark, which spreadsheets need to detect the encoding.</summary>
    /// <param name="stream">The target.</param>
    /// <param name="rows">The rows, starting with the column names.</param>
    /// <returns>The asynchronous write.</returns>
    internal static async Task WriteAsync(Stream stream, IEnumerable<string?[]> rows)
    {
        await using var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true);
        var line = new StringBuilder();
        foreach (var row in rows)
        {
            _ = line.Clear();
            for (var index = 0; index < row.Length; index++)
            {
                if (index > 0)
                {
                    _ = line.Append(',');
                }

                AppendValue(line, row[index] ?? string.Empty);
            }

            await writer.WriteAsync(line.Append("\r\n")).ConfigureAwait(false);
        }
    }

    /// <summary>Replaces the content of a file and releases the file.</summary>
    /// <param name="file">The file.</param>
    /// <param name="rows">The rows, starting with the column names.</param>
    /// <returns>The asynchronous write.</returns>
    private static async Task WriteAsync(IStorageFile file, IEnumerable<string?[]> rows)
    {
        using (file)
        {
            await using var stream = await file.OpenWriteAsync().ConfigureAwait(false);
            await WriteAsync(stream, rows).ConfigureAwait(false);
        }
    }

    /// <summary>Adds one value. Observed text can start like a formula, which a spreadsheet must not run.</summary>
    /// <param name="line">The line to extend.</param>
    /// <param name="value">The value.</param>
    private static void AppendValue(StringBuilder line, string value)
    {
        var text = value.Length > 0 && FormulaStarts.Contains(value[0], StringComparison.Ordinal) ? $"'{value}" : value;
        if (text.AsSpan().IndexOfAny(QuotedCharacters) < 0)
        {
            _ = line.Append(text);
            return;
        }

        _ = line.Append('"').Append(text.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
    }
}
