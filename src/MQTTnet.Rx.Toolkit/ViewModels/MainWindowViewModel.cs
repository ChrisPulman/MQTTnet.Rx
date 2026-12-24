// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Configuration;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>
/// Coordinates the Toolkit window. Each feature has its own partial file. A feature with a separate view model adds a property such as
/// <c>public FeatureViewModel Feature { get; } = context.Own(new FeatureViewModel(context));</c> to its partial file.
/// </summary>
/// <param name="context">The shared Toolkit services.</param>
/// <param name="layoutStore">The dashboard layout file.</param>
internal sealed partial class MainWindowViewModel(ToolkitContext context, DashboardLayoutStore layoutStore) : ViewModelBase, IDisposable, IAsyncDisposable
{
    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context = context;

    /// <summary>Tracks whether this view model has been disposed.</summary>
    private int _disposed;

    /// <summary>Stores the editable MQTT connection options.</summary>
    [Reactive]
    private ConnectionOptionsViewModel _connection = new(context.TimeProvider);

    /// <summary>Initializes a new instance of the <see cref="MainWindowViewModel"/> class.</summary>
    /// <param name="session">The MQTT session, which this view model owns.</param>
    public MainWindowViewModel(IToolkitSession session)
        : this(session, TimeProvider.System, PostToAvaloniaThread, null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MainWindowViewModel"/> class.</summary>
    /// <param name="session">The MQTT session, which this view model owns.</param>
    /// <param name="timeProvider">The clock used for log entries and update batches.</param>
    /// <param name="postToUi">Runs a callback on the UI thread.</param>
    /// <param name="dashboardLayoutPath">The dashboard layout file, or null for the default file.</param>
    internal MainWindowViewModel(
        IToolkitSession session,
        TimeProvider timeProvider,
        Action<Action> postToUi,
        string? dashboardLayoutPath)
        : this(
            new ToolkitContext(session, timeProvider, postToUi),
            new DashboardLayoutStore(dashboardLayoutPath ?? DashboardLayoutStore.DefaultPath))
    {
        ObserveSession();
        ObserveDevices();
        _context.Log.Add(
            ToolkitLogLevel.Info,
            "Toolkit",
            "Ready. Topic discovery is based on observed traffic and broker subscription activity; MQTT does not expose a complete topic catalog.");
        LoadDashboardLayout();
    }

    /// <summary>Gets a value indicating whether an operation is running.</summary>
    public bool IsBusy => Operations.IsBusy;

    /// <summary>Gets the log.</summary>
    public LogViewModel Log => _context.Log;

    /// <summary>Gets retained Toolkit log entries.</summary>
    public ObservableCollection<MqttLogEntry> LogEntries => Log.Entries;

    /// <summary>Gets the runner that shows the progress of MQTT operations.</summary>
    public OperationRunner Operations => _context.Operations;

    /// <summary>Gets quality of service values for UI selectors.</summary>
    public IReadOnlyList<MqttQualityOfServiceLevel> QualityOfServiceLevels { get; } =
        Enum.GetValues<MqttQualityOfServiceLevel>();

    /// <summary>Gets the current status text.</summary>
    public string Status => Operations.Status;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        ReleaseDashboard();
        try
        {
            await _context.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _connection.Dispose();
        }
    }

    /// <summary>Posts an action to the Avalonia UI thread after pending user input.</summary>
    /// <param name="action">The action to run.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void PostToAvaloniaThread(Action action) => Dispatcher.UIThread.Post(action, DispatcherPriority.Background);

    /// <summary>Trims an observable collection to a maximum retained size.</summary>
    /// <typeparam name="T">The collection item type.</typeparam>
    /// <param name="collection">The collection to trim.</param>
    /// <param name="maximum">The maximum number of retained items.</param>
    private static void Trim<T>(ObservableCollection<T> collection, int maximum)
    {
        while (collection.Count > maximum)
        {
            collection.RemoveAt(collection.Count - 1);
        }
    }

    /// <summary>Connects the session outputs to the window. Under heavy traffic, messages and packet entries can be dropped, but no other events.</summary>
    private void ObserveSession()
    {
        Operations.PropertyChanged += (_, change) => this.RaisePropertyChanged(change.PropertyName);
        var session = _context.Session;
        var ui = _context.Ui;
        _ = _context.Own(session.Connection.SubscribePrimitives(change => ui.Post(() => ShowConnection(change))));
        _ = _context.Own(session.BrokerChanges.SubscribePrimitives(broker => ui.Post(() => IsBrokerRunning = broker is not null)));
        _ = _context.Own(session.Messages.SubscribePrimitives(message => ui.EnqueueOrDrop(() => ShowMessage(message.Message))));
        _ = _context.Own(session.TopicIssues.SubscribePrimitives(issue => ui.EnqueueOrDrop(() => ShowTopicIssue(issue))));
        _ = _context.Own(session.Log.SubscribePrimitives(entry =>
        {
            if (entry.Level == ToolkitLogLevel.Trace)
            {
                ui.EnqueueOrDrop(() => Log.Add(entry));
                return;
            }

            ui.Enqueue(() => Log.Add(entry));
        }));
    }
}
