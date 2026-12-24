// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Records trace output so a test can wait for one diagnostic written by a bridge.</summary>
/// <remarks>Trace listeners are process-wide, so tests search for text that only they produce.</remarks>
internal sealed class BridgeTraceRecorder : TraceListener
{
    /// <summary>Synchronizes the recorded text and the waiting tests.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores all recorded text.</summary>
    private readonly StringBuilder _text = new();

    /// <summary>Stores the texts tests are waiting for.</summary>
    private readonly List<(string Text, TaskCompletionSource Seen)> _waiters = [];

    /// <summary>Initializes a new instance of the <see cref="BridgeTraceRecorder"/> class.</summary>
    private BridgeTraceRecorder()
    {
    }

    /// <inheritdoc/>
    public override void Write(string? message)
    {
        lock (_gate)
        {
            _ = _text.Append(message);
            var recorded = _text.ToString();
            foreach (var (text, seen) in _waiters)
            {
                if (recorded.Contains(text, StringComparison.Ordinal))
                {
                    _ = seen.TrySetResult();
                }
            }
        }
    }

    /// <inheritdoc/>
    public override void WriteLine(string? message) => Write($"{message}{Environment.NewLine}");

    /// <summary>Creates a recorder and registers it with the trace listeners.</summary>
    /// <returns>The active recorder.</returns>
    internal static BridgeTraceRecorder Start()
    {
        var recorder = new BridgeTraceRecorder();
        _ = Trace.Listeners.Add(recorder);
        return recorder;
    }

    /// <summary>Waits until the trace output contains a text.</summary>
    /// <param name="text">The text to wait for.</param>
    /// <param name="timeout">The maximum wait.</param>
    /// <returns>A task that completes when the text was traced.</returns>
    internal Task WaitForAsync(string text, TimeSpan timeout)
    {
        var seen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_text.ToString().Contains(text, StringComparison.Ordinal))
            {
                return Task.CompletedTask;
            }

            _waiters.Add((text, seen));
        }

        return seen.Task.WaitAsync(timeout);
    }

    /// <summary>Gets whether the trace output contains a text.</summary>
    /// <param name="text">The text to find.</param>
    /// <returns><see langword="true"/> when the text was traced.</returns>
    internal bool Contains(string text)
    {
        lock (_gate)
        {
            return _text.ToString().Contains(text, StringComparison.Ordinal);
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        Trace.Listeners.Remove(this);
        base.Dispose(disposing);
    }
}
