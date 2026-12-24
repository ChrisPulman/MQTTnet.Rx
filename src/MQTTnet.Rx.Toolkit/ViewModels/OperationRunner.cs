// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Runs one MQTT operation at a time and shows its progress and outcome.</summary>
/// <param name="ui">Runs state changes on the UI thread.</param>
/// <param name="log">Receives failures.</param>
internal sealed partial class OperationRunner(UiEventQueue ui, LogViewModel log) : ViewModelBase, IDisposable
{
    /// <summary>Cancels the running operation when the application closes.</summary>
    private readonly CancellationTokenSource _shutdown = new();

    /// <summary>Tracks whether an operation is running.</summary>
    private int _isRunning;

    /// <summary>Stores whether an operation is running, for display.</summary>
    [Reactive]
    private bool _isBusy;

    /// <summary>Stores the current status text.</summary>
    [Reactive]
    private string _status = "Disconnected";

    /// <inheritdoc/>
    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
    }

    /// <summary>Runs an operation and reports its outcome with the default texts.</summary>
    /// <param name="operation">The displayed operation name.</param>
    /// <param name="action">The operation. It starts on the calling thread. The session limits the duration of each broker exchange.</param>
    /// <returns>A task that completes when the operation has finished or failed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task RunAsync(string operation, Func<CancellationToken, Task> action) =>
        RunWithStatusAsync(
            operation,
            async cancellationToken =>
            {
                await action(cancellationToken).ConfigureAwait(false);
                return $"{operation} complete";
            });

    /// <summary>Runs an operation that supplies its own final status text.</summary>
    /// <param name="operation">The displayed operation name.</param>
    /// <param name="action">The operation. It starts on the calling thread. The session limits the duration of each broker exchange.</param>
    /// <returns>A task that completes when the operation has finished or failed.</returns>
    internal async Task RunWithStatusAsync(string operation, Func<CancellationToken, Task<string>> action)
    {
        if (Interlocked.Exchange(ref _isRunning, 1) != 0)
        {
            log.Add(ToolkitLogLevel.Warning, operation, "Another MQTT operation is already running.");
            return;
        }

        Show(true, $"{operation} running");
        var finalStatus = $"{operation} failed";
        try
        {
            finalStatus = await action(_shutdown.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            WriteFailure(operation, exception);
        }
        finally
        {
            _ = Interlocked.Exchange(ref _isRunning, 0);
            Show(false, finalStatus);
        }
    }

    /// <summary>Adds a failure to the log from any thread.</summary>
    /// <param name="operation">The displayed operation name.</param>
    /// <param name="exception">The failure.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void WriteFailure(string operation, Exception exception) =>
        ui.Post(() => log.Add(new(log.Now, ToolkitLogLevel.Error, operation, exception.Message) { Detail = exception.ToString() }));

    /// <summary>Shows the busy state and the status text.</summary>
    /// <param name="isBusy">Whether an operation is running.</param>
    /// <param name="status">The status text.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Show(bool isBusy, string status) => ui.Post(() =>
    {
        IsBusy = isBusy;
        Status = status;
    });
}
