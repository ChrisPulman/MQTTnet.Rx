// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Records trace messages while it is active.</summary>
/// <remarks>Tests run in parallel, so a test must look for text that only its own failure contains.</remarks>
[DebuggerDisplay("TraceRecorder: {_messages.Values.Count} messages")]
public sealed class TraceRecorder : TraceListener
{
    /// <summary>The recorded messages.</summary>
    private readonly ValueRecorder<string> _messages = new();

    /// <summary>Starts recording trace messages.</summary>
    /// <returns>The recorder, which stops when it is disposed.</returns>
    public static TraceRecorder Start()
    {
        var recorder = new TraceRecorder();
        _ = Trace.Listeners.Add(recorder);
        return recorder;
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override void Write(string? message) => WriteLine(message);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override void WriteLine(string? message) => _messages.Add(message ?? string.Empty);

    /// <summary>Waits until a message contains the text.</summary>
    /// <param name="text">The text to find.</param>
    /// <param name="timeout">The longest wait for each further message.</param>
    /// <returns>A task that completes when the text was traced.</returns>
    public async Task WaitForTextAsync(string text, TimeSpan timeout)
    {
        var count = 0;
        while (true)
        {
            var messages = await _messages.WaitForCountAsync(count + 1, timeout).ConfigureAwait(false);
            for (; count < messages.Count; count++)
            {
                if (messages[count].Contains(text, StringComparison.Ordinal))
                {
                    return;
                }
            }
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        Trace.Listeners.Remove(this);
        base.Dispose(disposing);
    }
}
