// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>A main view model over a fake session. UI callbacks run at once on the calling thread.</summary>
internal sealed class ToolkitModelHost : IAsyncDisposable
{
    /// <summary>Stores the directory of the dashboard layout.</summary>
    private readonly TemporaryDirectory _directory = new();

    /// <summary>Initializes a new instance of the <see cref="ToolkitModelHost"/> class with a clock that stands still.</summary>
    internal ToolkitModelHost()
        : this(new ManualTimeProvider())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ToolkitModelHost"/> class.</summary>
    /// <param name="timeProvider">The clock of the view model. A manual clock keeps delayed updates on the test thread.</param>
    internal ToolkitModelHost(TimeProvider timeProvider)
        : this(timeProvider, static action => action())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ToolkitModelHost"/> class.</summary>
    /// <param name="timeProvider">The clock of the view model.</param>
    /// <param name="postToUi">Runs a callback on the UI thread. A window needs this when the tested code changes it from other threads.</param>
    internal ToolkitModelHost(TimeProvider timeProvider, Action<Action> postToUi) => Model = new(Session, timeProvider, postToUi, LayoutPath);

    /// <summary>Gets the path of the dashboard layout file.</summary>
    internal string LayoutPath => Path.Combine(_directory.Path, "layout.json");

    /// <summary>Gets the view model.</summary>
    internal MainWindowViewModel Model { get; }

    /// <summary>Gets the session behind the view model.</summary>
    internal FakeToolkitSession Session { get; } = new();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await Model.DisposeAsync();
        _directory.Dispose();
    }

    /// <summary>Finds the messages of a log source.</summary>
    /// <param name="source">The log source.</param>
    /// <returns>The messages, starting with the newest.</returns>
    internal IReadOnlyList<string> FindLog(string source)
    {
        List<string> messages = [];
        foreach (var entry in Model.LogEntries)
        {
            if (entry.Source == source)
            {
                messages.Add(entry.Message);
            }
        }

        return messages;
    }
}
