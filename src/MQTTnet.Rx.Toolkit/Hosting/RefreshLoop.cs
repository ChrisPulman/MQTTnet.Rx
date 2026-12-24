// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Repeats an action after a fixed pause, or at once when it is requested. Two runs never overlap.</summary>
internal sealed class RefreshLoop : IDisposable
{
    /// <summary>The repeated action.</summary>
    private readonly Func<CancellationToken, Task> _action;

    /// <summary>Holds at most one request.</summary>
    private readonly Channel<bool> _requests =
        System.Threading.Channels.Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <summary>Receives the failures.</summary>
    private readonly Action<Exception> _reportFailure;

    /// <summary>Stops the loop.</summary>
    private readonly CancellationTokenSource _stop = new();

    /// <summary>Requests the next run.</summary>
    private readonly ITimer _timer;

    /// <summary>Initializes a new instance of the <see cref="RefreshLoop"/> class. The first run starts after the pause.</summary>
    /// <param name="timeProvider">Provides the timer.</param>
    /// <param name="pause">The time between the end of a run and the next one.</param>
    /// <param name="action">The repeated action. It runs on a thread of the thread pool.</param>
    /// <param name="reportFailure">Receives the failures. The loop continues after a failure.</param>
    internal RefreshLoop(TimeProvider timeProvider, TimeSpan pause, Func<CancellationToken, Task> action, Action<Exception> reportFailure)
    {
        _action = action;
        _reportFailure = reportFailure;
        _timer = timeProvider.CreateTimer(static state => ((RefreshLoop)state!).Request(), this, pause, Timeout.InfiniteTimeSpan);
        var token = _stop.Token;
        Completion = Task.Run(() => RunAsync(pause, token), CancellationToken.None);
    }

    /// <summary>Gets a task that completes when the loop has ended after <see cref="Dispose"/>.</summary>
    internal Task Completion { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _stop.Cancel();
        _timer.Dispose();
        _stop.Dispose();
    }

    /// <summary>Requests a run without waiting for the end of the pause.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Request() => _ = _requests.Writer.TryWrite(true);

    /// <summary>Runs the action until the loop is disposed.</summary>
    /// <param name="pause">The time between the end of a run and the next one.</param>
    /// <param name="cancellationToken">Stops the loop.</param>
    /// <returns>The asynchronous operation.</returns>
    private async Task RunAsync(TimeSpan pause, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                _ = await _requests.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                await RunOnceAsync(cancellationToken).ConfigureAwait(false);
                _ = _timer.Change(pause, Timeout.InfiniteTimeSpan);
            }
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // The loop has been disposed.
        }
    }

    /// <summary>Runs the action once.</summary>
    /// <param name="cancellationToken">Stops the action.</param>
    /// <returns>The asynchronous operation.</returns>
    /// <exception cref="OperationCanceledException">The loop has been disposed.</exception>
    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _action(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _reportFailure(exception);
        }
    }
}
