// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Packets;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>
/// Supplies the services shared by all Toolkit view models: the session, the clock, the UI queue, the log and the operation runner. It owns
/// the session and the view models registered with <see cref="Own"/>.
/// </summary>
internal sealed class ToolkitContext : IAsyncDisposable
{
    /// <summary>Stores the resources released before the session.</summary>
    private readonly List<IDisposable> _owned = [];

    /// <summary>Initializes a new instance of the <see cref="ToolkitContext"/> class.</summary>
    /// <param name="session">The MQTT session.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="postToUi">Runs a callback on the UI thread.</param>
    internal ToolkitContext(IToolkitSession session, TimeProvider timeProvider, Action<Action> postToUi)
    {
        Session = session;
        TimeProvider = timeProvider;
        Log = new(timeProvider);
        Ui = new(
            timeProvider,
            postToUi,
            dropped => Log.Add(ToolkitLogLevel.Warning, "Toolkit", $"{dropped} observed events were not shown, because they arrived faster than the window can display them."));
        Operations = Own(new OperationRunner(Ui, Log));
        PacketFeed = Own(new PacketFeed(session));
    }

    /// <summary>Gets the log shown to the user.</summary>
    internal LogViewModel Log { get; }

    /// <summary>Gets the runner for MQTT operations started by the user.</summary>
    internal OperationRunner Operations { get; }

    /// <summary>Gets the decoded packets of the session.</summary>
    internal PacketFeed PacketFeed { get; }

    /// <summary>Gets the MQTT session.</summary>
    internal IToolkitSession Session { get; }

    /// <summary>Gets the clock.</summary>
    internal TimeProvider TimeProvider { get; }

    /// <summary>Gets the queue that moves events to the UI thread.</summary>
    internal UiEventQueue Ui { get; }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        for (var index = _owned.Count - 1; index >= 0; index--)
        {
            _owned[index].Dispose();
        }

        _owned.Clear();
        await Session.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Registers a resource, such as a view model or a subscription, that is released when the main window closes.</summary>
    /// <typeparam name="T">The resource type.</typeparam>
    /// <param name="resource">The resource.</param>
    /// <returns>The same resource.</returns>
    internal T Own<T>(T resource)
        where T : IDisposable
    {
        _owned.Add(resource);
        return resource;
    }
}
