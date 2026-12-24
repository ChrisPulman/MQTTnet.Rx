// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Combines any number of change notifications into one update of the window after a short delay.</summary>
internal sealed class RefreshTimer : IDisposable
{
    /// <summary>The time between two updates.</summary>
    private readonly TimeSpan _interval;

    /// <summary>Runs after the delay.</summary>
    private readonly ITimer _timer;

    /// <summary>Tracks whether an update is already planned.</summary>
    private int _isPlanned;

    /// <summary>Initializes a new instance of the <see cref="RefreshTimer"/> class.</summary>
    /// <param name="timeProvider">Supplies the timer.</param>
    /// <param name="ui">Runs the update on the UI thread.</param>
    /// <param name="interval">The time between two updates.</param>
    /// <param name="refresh">Updates the window.</param>
    internal RefreshTimer(TimeProvider timeProvider, UiEventQueue ui, TimeSpan interval, Action refresh)
    {
        _interval = interval;
        _timer = timeProvider.CreateTimer(
            _ => ui.Post(() =>
            {
                // Changes that arrive during the update need another one.
                Volatile.Write(ref _isPlanned, 0);
                refresh();
            }),
            null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _timer.Dispose();

    /// <summary>Plans an update unless one is already planned.</summary>
    internal void Request()
    {
        if (Interlocked.Exchange(ref _isPlanned, 1) == 0)
        {
            _ = _timer.Change(_interval, Timeout.InfiniteTimeSpan);
        }
    }
}
