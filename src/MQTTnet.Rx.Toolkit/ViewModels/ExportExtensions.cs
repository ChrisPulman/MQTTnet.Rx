// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Platform.Storage;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Saves tables to files chosen by the user and reports the outcome in the log.</summary>
internal static class ExportExtensions
{
    /// <summary>The source of the log entries.</summary>
    private const string Operation = "Export";

    /// <summary>Extends the shared Toolkit services.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    extension(ToolkitContext context)
    {
        /// <summary>Asks for a file and writes a table to it.</summary>
        /// <param name="storage">Shows the file dialog.</param>
        /// <param name="name">The table name used for the dialog and the suggested file.</param>
        /// <param name="rows">The rows, starting with the column names. They are read on a background thread.</param>
        /// <returns>A task that completes when the file is written, the user cancelled or the failure is logged.</returns>
        internal async Task ExportAsync(IStorageProvider storage, string name, IEnumerable<string?[]> rows)
        {
            try
            {
                var fileName = $"mqtt-{name}-{context.TimeProvider.GetLocalNow():yyyyMMdd-HHmmss}";
                var written = await TableExport.SaveAsync(storage, $"Export {name}", fileName, rows).ConfigureAwait(false);
                if (written is not null)
                {
                    context.Ui.Post(() => context.Log.Add(ToolkitLogLevel.Info, Operation, $"The {name} were written to {written}."));
                }
            }
            catch (Exception exception)
            {
                context.Operations.WriteFailure(Operation, exception);
            }
        }
    }
}
