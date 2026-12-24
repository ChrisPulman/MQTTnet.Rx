// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Runs one long task of a feature that the user can cancel. Its members belong to the UI thread.</summary>
/// <param name="context">The shared Toolkit services.</param>
/// <param name="name">The displayed task name.</param>
/// <param name="hint">The text shown before the first run.</param>
internal sealed partial class BackgroundJob(ToolkitContext context, string name, string hint) : ViewModelBase, IDisposable
{
    /// <summary>Cancels the running task.</summary>
    private CancellationTokenSource? _cancellation;

    /// <summary>Stores whether the task is running.</summary>
    [Reactive]
    private bool _isRunning;

    /// <summary>Stores the progress or the result.</summary>
    [Reactive]
    private string _status = hint;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        Cancel();
        _cancellation?.Dispose();
    }

    /// <summary>Cancels the running task.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Cancel() => _cancellation?.Cancel();

    /// <summary>Runs the task and shows its result. A second call during a run has no effect.</summary>
    /// <param name="action">The task, which starts on the calling thread and returns the final status text.</param>
    /// <returns>A task that completes when the task has finished, failed or been cancelled.</returns>
    internal async Task RunAsync(Func<CancellationToken, Task<string>> action)
    {
        if (IsRunning)
        {
            return;
        }

        IsRunning = true;
        Status = $"{name} is running.";
        var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        MqttLogEntry? failure = null;
        string status;
        try
        {
            status = await action(cancellation.Token).ConfigureAwait(false);
        }
        catch (Exception) when (cancellation.IsCancellationRequested)
        {
            status = $"{name} was cancelled.";
        }
        catch (Exception exception)
        {
            status = $"{name} failed: {exception.Message}";
            failure = new(context.Log.Now, ToolkitLogLevel.Error, name, exception.Message) { Detail = exception.ToString() };
        }

        // The queue keeps the order, so results posted by the task are shown before the final status.
        context.Ui.Post(() =>
        {
            _cancellation = null;
            cancellation.Dispose();
            IsRunning = false;
            Status = status;
            if (failure is not null)
            {
                context.Log.Add(failure);
            }
        });
    }
}
