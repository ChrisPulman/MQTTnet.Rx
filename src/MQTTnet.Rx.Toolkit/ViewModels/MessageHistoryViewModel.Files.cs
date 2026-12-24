// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Exports the listed messages, opens captures and replays them.</summary>
internal sealed partial class MessageHistoryViewModel
{
    /// <summary>The source of the log entries.</summary>
    private const string FileSource = "Messages";

    /// <summary>The file type of captures.</summary>
    private static readonly PickedFileType CaptureType = new("JSON Lines capture", "jsonl");

    /// <summary>The file type for spreadsheets.</summary>
    private static readonly PickedFileType TableType = new("CSV table", "csv");

    /// <summary>Stores the result of the latest file operation.</summary>
    [Reactive]
    private string _fileStatus = string.Empty;

    /// <summary>Gets or sets the file dialogs, which the view supplies.</summary>
    internal IFilePicker? Files { get; set; }

    /// <summary>Describes an opened capture.</summary>
    /// <param name="capture">The capture.</param>
    /// <returns>The text.</returns>
    private static string DescribeCapture(MessageCapture capture)
    {
        var skipped = capture.SkippedLines == 0 ? string.Empty : $" Unreadable lines: {capture.SkippedLines:N0}. {capture.FirstProblem}";
        var limit = capture.IsComplete ? string.Empty : " The file contains more messages than fit into memory; only the first ones were read.";
        return $"Capture {capture.Name}. Live messages are still recorded.{limit}{skipped}";
    }

    /// <summary>Shows the recorded messages again.</summary>
    [ReactiveCommand]
    private void CloseCapture()
    {
        Replay.Stop();
        ShowCapture(null);
    }

    /// <summary>Writes the listed messages to a file chosen by the user.</summary>
    /// <param name="type">The file type.</param>
    /// <param name="writeAsync">Writes the messages, starting with the oldest.</param>
    /// <returns>A task that completes when the file is written or the dialog was cancelled.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ExportAsync(PickedFileType type, Func<Stream, IReadOnlyList<StoredMessage>, CancellationToken, Task> writeAsync) => RunFileOperationAsync(
        "Export",
        async files =>
        {
            var messages = GetListedMessages();
            var name = $"mqtt-messages-{_context.TimeProvider.GetLocalNow():yyyyMMdd-HHmmss}";
            if (await files.PickToSaveAsync("Export the listed messages", name, type).ConfigureAwait(true) is not { } file)
            {
                return null;
            }

            await Task.Run(async () =>
            {
                var stream = await file.OpenAsync().ConfigureAwait(false);
                await using (stream.ConfigureAwait(false))
                {
                    await writeAsync(stream, messages, CancellationToken.None).ConfigureAwait(false);
                }
            }).ConfigureAwait(true);
            FileStatus = $"Messages exported to {file.Name}: {messages.Length:N0}.";
            return FileStatus;
        });

    /// <summary>Exports the listed messages as a table for spreadsheets.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ExportCsvAsync() => ExportAsync(TableType, CsvExport.WriteAsync);

    /// <summary>Exports the listed messages as a capture.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ExportCaptureAsync() => ExportAsync(CaptureType, CaptureWriter.WriteAsync);

    /// <summary>Gets the listed messages in the order of their arrival.</summary>
    /// <returns>The messages, starting with the oldest.</returns>
    private StoredMessage[] GetListedMessages()
    {
        StoredMessage[] messages = [.. Rows];
        Array.Reverse(messages);
        return messages;
    }

    /// <summary>Opens a capture chosen by the user and lists its messages.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OpenCaptureAsync() => RunFileOperationAsync("Open capture", async files =>
    {
        if (await files.PickToOpenAsync("Open a capture", CaptureType).ConfigureAwait(true) is not { } file)
        {
            return null;
        }

        var capture = await Task.Run(async () =>
        {
            var stream = await file.OpenAsync().ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                return await CaptureReader.ReadAsync(
                    file.Name,
                    stream,
                    MessageStore.MaximumCapacity,
                    MessageStore.DefaultMaximumBytes,
                    CancellationToken.None).ConfigureAwait(false);
            }
        }).ConfigureAwait(true);
        Replay.Stop();
        ShowCapture(capture);
        return $"Messages read from {file.Name}: {capture.Messages.Count:N0}.";
    });

    /// <summary>Runs a file operation and reports its outcome.</summary>
    /// <param name="operation">The operation name shown to the user.</param>
    /// <param name="action">The operation. It returns the text for the log, or null when the user cancelled the dialog.</param>
    /// <returns>A task that completes when the operation has finished or failed.</returns>
    private async Task RunFileOperationAsync(string operation, Func<IFilePicker, Task<string?>> action)
    {
        if (Files is not { } files)
        {
            return;
        }

        try
        {
            if (await action(files).ConfigureAwait(true) is { } outcome)
            {
                _context.Log.Add(ToolkitLogLevel.Info, FileSource, outcome);
            }
        }
        catch (Exception exception)
        {
            FileStatus = $"{operation} failed. {exception.Message}";
            _context.Operations.WriteFailure(FileSource, exception);
        }
    }

    /// <summary>Lists the messages of a capture, or the recorded messages.</summary>
    /// <param name="capture">The capture, or null for the recorded messages.</param>
    private void ShowCapture(MessageCapture? capture)
    {
        _capture = capture;
        FileStatus = string.Empty;
        this.RaisePropertyChanged(nameof(IsCaptureOpen));
        Rebuild();
    }

    /// <summary>Publishes the listed messages of the capture.</summary>
    /// <returns>A task that completes when the replay has ended.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task StartReplayAsync() => Replay.RunAsync(GetListedMessages());
}
