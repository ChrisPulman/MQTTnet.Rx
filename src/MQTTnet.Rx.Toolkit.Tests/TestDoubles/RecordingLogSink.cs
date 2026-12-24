// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Avalonia.Logging;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Stores the problems of the workspace bindings reported by Avalonia.</summary>
internal sealed class RecordingLogSink : ILogSink, IDisposable
{
    /// <summary>Stores the sink that was active before the test.</summary>
    private readonly ILogSink? _previous = Logger.Sink;

    /// <summary>Gets the reported problems.</summary>
    internal ConcurrentQueue<string> Problems { get; } = [];

    /// <inheritdoc/>
    public void Dispose() => Logger.Sink = _previous;

    /// <inheritdoc/>
    public bool IsEnabled(LogEventLevel level, string area) => level >= LogEventLevel.Warning && area == LogArea.Binding;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
        Log(level, area, source, messageTemplate, []);

    /// <inheritdoc/>
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        // Templates of the control libraries report their own problems.
        var problem = $"{source}: {messageTemplate} [{string.Join(", ", propertyValues)}]";
        if (IsEnabled(level, area) && !problem.Contains("$templatedParent", StringComparison.Ordinal))
        {
            Problems.Enqueue(problem);
        }
    }

    /// <summary>Installs a new sink until it is disposed.</summary>
    /// <returns>The active sink.</returns>
    internal static RecordingLogSink Install()
    {
        var sink = new RecordingLogSink();
        Logger.Sink = sink;
        return sink;
    }
}
