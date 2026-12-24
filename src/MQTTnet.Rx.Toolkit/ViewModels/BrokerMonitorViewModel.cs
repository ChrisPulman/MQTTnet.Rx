// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows the clients, sessions, subscriptions, retained messages and problems of the embedded broker.</summary>
internal sealed partial class BrokerMonitorViewModel : ViewModelBase, IDisposable
{
    /// <summary>The time between two updates.</summary>
    internal static readonly TimeSpan RefreshPause = TimeSpan.FromSeconds(1);

    /// <summary>The state without a broker.</summary>
    private const string StoppedState = "Stopped";

    /// <summary>The explanation without a broker. It has two lines like the load, so that the window does not move at the start.</summary>
    private const string StoppedHint = """
        Start the broker to let MQTT clients connect to this computer without another server.
        This tab then shows its clients, sessions, subscriptions, retained messages and problems.
        """;

    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Stores the subscription to the broker changes.</summary>
    private readonly IDisposable _subscription;

    /// <summary>Stores the filter for all tables.</summary>
    [Reactive]
    private string _filter = string.Empty;

    /// <summary>Stores whether the broker is running.</summary>
    [Reactive]
    private bool _isRunning;

    /// <summary>Stores the summary of the load.</summary>
    [Reactive]
    private string _load = StoppedHint;

    /// <summary>Repeats the updates while the broker is running.</summary>
    private RefreshLoop? _loop;

    /// <summary>Stores the monitor of the running broker. Only the UI thread uses it.</summary>
    private BrokerMonitor? _monitor;

    /// <summary>Stores the latest load, from which the message rates are calculated.</summary>
    private BrokerStatistics? _previous;

    /// <summary>Stores the summary of the problems.</summary>
    [Reactive]
    private string _problemSummary = string.Empty;

    /// <summary>Stores whether and where the broker is running.</summary>
    [Reactive]
    private string _state = StoppedState;

    /// <summary>Initializes a new instance of the <see cref="BrokerMonitorViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal BrokerMonitorViewModel(ToolkitContext context)
    {
        _context = context;
        PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(Filter))
            {
                Volatile.Read(ref _loop)?.Request();
            }
        };
        _subscription = context.Session.BrokerChanges.SubscribePrimitives(Observe);
    }

    /// <summary>Gets the connected clients.</summary>
    public LiveTable<BrokerClientInfo> Clients { get; } = new(static client => client.ClientId);

    /// <summary>Gets the problems.</summary>
    public LiveTable<BrokerIncident> Problems { get; } = new(static incident => $"{incident.Kind}\0{incident.ClientId}\0{incident.Detail}");

    /// <summary>Gets the retained messages.</summary>
    public LiveTable<BrokerRetainedMessageInfo> RetainedMessages { get; } = new(static message => message.Topic);

    /// <summary>Gets the sessions.</summary>
    public LiveTable<BrokerSessionInfo> Sessions { get; } = new(static session => session.ClientId);

    /// <summary>Gets the subscriptions.</summary>
    public LiveTable<BrokerSubscriptionInfo> Subscriptions { get; } = new(static subscription => $"{subscription.ClientId}\0{subscription.TopicFilter}");

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscription.Dispose();
        Replace(null);
    }

    /// <summary>Shows a state of the broker.</summary>
    /// <param name="snapshot">The state.</param>
    internal void Show(BrokerSnapshot snapshot)
    {
        Show(Clients, snapshot.Clients);
        Show(Sessions, snapshot.Sessions);
        Show(Subscriptions, snapshot.Subscriptions);
        Show(RetainedMessages, snapshot.RetainedMessages);
        Show(Problems, snapshot.Incidents);
        Load = BrokerFormat.DescribeLoad(snapshot.Statistics, _previous);
        ProblemSummary = BrokerFormat.DescribeProblems(snapshot.Statistics.Incidents, snapshot.UnlistedIncidents);
        _previous = snapshot.Statistics;
    }

    /// <summary>Shows a page in a table.</summary>
    /// <typeparam name="T">The entry type.</typeparam>
    /// <param name="table">The table.</param>
    /// <param name="page">The page.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Show<T>(LiveTable<T> table, BrokerPage<T> page)
        where T : class => table.Show(page.Items, page.Total, page.Note);

    /// <summary>Removes the listed problems.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ClearProblemsAsync() => RunAsync("Clear problems", static monitor =>
    {
        monitor.ClearIncidents();
        return Task.CompletedTask;
    });

    /// <summary>Removes every retained message.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ClearRetainedMessagesAsync() => RunAsync("Delete all retained messages", static monitor => monitor.DeleteRetainedMessagesAsync());

    /// <summary>Removes the selected retained message.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task DeleteRetainedMessageAsync() => RunAsync(
        "Delete retained message",
        RetainedMessages.Selected,
        static (monitor, message) => monitor.DeleteRetainedMessageAsync(message.Topic));

    /// <summary>Removes the selected session.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task DeleteSessionAsync() => RunAsync(
        "Delete session",
        Sessions.Selected,
        static (monitor, session) => monitor.DeleteSessionAsync(session.ClientId));

    /// <summary>Closes the connection of the selected client.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task DisconnectClientAsync() => RunAsync(
        "Disconnect client",
        Clients.Selected,
        static (monitor, client) => monitor.DisconnectAsync(client.ClientId));

    /// <summary>Follows the start and stop of the broker.</summary>
    /// <param name="broker">The running broker, or null.</param>
    private void Observe(EmbeddedBroker? broker)
    {
        Replace(null);
        _context.Ui.Post(() =>
        {
            _monitor = broker?.Monitor;
            IsRunning = broker is not null;
            State = broker is null ? StoppedState : $"Running on {broker.Options.Describe()} since {broker.StartedAt:T}";
            Show(BrokerSnapshot.Empty);
            Load = broker is null ? StoppedHint : string.Empty;
            _previous = null;
        });
        if (broker?.Monitor is not { } monitor)
        {
            return;
        }

        var loop = new RefreshLoop(
            _context.TimeProvider,
            RefreshPause,
            cancellationToken => RefreshAsync(monitor, cancellationToken),
            exception => _context.Operations.WriteFailure("Broker monitor", exception));
        Replace(loop);
        loop.Request();
    }

    /// <summary>Reads the state of the broker and waits until it is shown, so that updates cannot pile up.</summary>
    /// <param name="monitor">The monitor of the broker.</param>
    /// <param name="cancellationToken">Stops the update.</param>
    /// <returns>The asynchronous operation.</returns>
    private async Task RefreshAsync(BrokerMonitor monitor, CancellationToken cancellationToken)
    {
        var snapshot = await monitor.CaptureAsync(Filter.Trim()).ConfigureAwait(false);
        var shown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _context.Ui.Enqueue(() =>
        {
            // The broker can have been stopped after the state was read.
            if (ReferenceEquals(_monitor, monitor))
            {
                Show(snapshot);
            }

            shown.SetResult();
        });
        await shown.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Replaces the loop that updates the tables.</summary>
    /// <param name="loop">The new loop, or null.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Replace(RefreshLoop? loop) => Interlocked.Exchange(ref _loop, loop)?.Dispose();

    /// <summary>Changes the running broker and updates the tables.</summary>
    /// <param name="operation">The displayed operation name.</param>
    /// <param name="action">The change.</param>
    /// <returns>A task that completes when the change has finished or failed.</returns>
    private Task RunAsync(string operation, Func<BrokerMonitor, Task> action) => _monitor is not { } monitor
        ? Task.CompletedTask
        : _context.Operations.RunAsync(operation, async _ =>
        {
            await action(monitor).ConfigureAwait(false);
            Volatile.Read(ref _loop)?.Request();
        });

    /// <summary>Changes the entry of a selected row.</summary>
    /// <typeparam name="T">The entry type.</typeparam>
    /// <param name="operation">The displayed operation name.</param>
    /// <param name="selected">The selected row, or null.</param>
    /// <param name="action">The change.</param>
    /// <returns>A task that completes when the change has finished or failed.</returns>
    private Task RunAsync<T>(string operation, LiveRow<T>? selected, Func<BrokerMonitor, T, Task> action)
        where T : class => selected is null
            ? Task.CompletedTask
            : RunAsync(operation, monitor => action(monitor, selected.Data));
}
