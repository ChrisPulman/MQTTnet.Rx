// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using Avalonia.Platform.Storage;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Exchanges;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Lists requests with their answers and the problems found in them.</summary>
internal sealed partial class ExchangesViewModel : ViewModelBase, IDisposable
{
    /// <summary>The time between two updates. An open exchange needs an update each time, because its waiting time grows.</summary>
    internal static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);

    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Stores the event subscription of the running broker.</summary>
    private readonly SwapDisposable _broker = new();

    /// <summary>Limits how often the tables change.</summary>
    private readonly RefreshTimer _refresh;

    /// <summary>Stores the selection of the table.</summary>
    private readonly RowSelection<ExchangeRow> _selection = new();

    /// <summary>Stores the resources of this view model.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Pairs the packets.</summary>
    private readonly ExchangeTracker _tracker;

    /// <summary>Stores the latest state of the tracker.</summary>
    private ExchangeReport _report = new([], [], 0, 0, 0);

    /// <summary>Stores the text to find.</summary>
    [Reactive]
    private string _searchText = string.Empty;

    /// <summary>Stores the selected observer.</summary>
    [Reactive]
    private SelectorItem<MessageOrigin?>? _selectedOrigin;

    /// <summary>Stores the selected group of exchanges.</summary>
    [Reactive]
    private SelectorItem<ExchangeSelection>? _selectedSelection;

    /// <summary>Stores the time in milliseconds after which an exchange is slow.</summary>
    [Reactive]
    private int _slowMilliseconds = 1_000;

    /// <summary>Stores the numbers of each kind of exchange.</summary>
    [Reactive]
    private IReadOnlyList<ExchangeSummary> _statistics = [];

    /// <summary>Stores the number of listed and open exchanges.</summary>
    [Reactive]
    private string _summary = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="ExchangesViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal ExchangesViewModel(ToolkitContext context)
    {
        _context = context;
        _tracker = new(new(context.Session.Subscriptions));
        _selectedSelection = Selections[0];
        _selectedOrigin = Origins[0];
        _refresh = new(context.TimeProvider, context.Ui, RefreshInterval, Refresh);
        _subscriptions.Add(context.PacketFeed.Packets.SubscribePrimitives(packet =>
        {
            _tracker.Observe(packet);
            _refresh.Request();
        }));
        _subscriptions.Add(context.Session.Connection.SubscribePrimitives(change =>
        {
            if (change.State is ConnectionState.Disconnected or ConnectionState.Reconnecting)
            {
                Interrupt(MessageOrigin.Client, null);
            }
        }));
        _subscriptions.Add(context.Session.BrokerChanges.SubscribePrimitives(Follow));
        PropertyChanged += (_, change) => OnChanged(change.PropertyName);
        Show();
    }

    /// <summary>Gets the listed exchanges, starting with the newest.</summary>
    public RowCollection<ExchangeRow> Exchanges { get; } = [];

    /// <summary>Gets the observers offered by the filter.</summary>
    public IReadOnlyList<SelectorItem<MessageOrigin?>> Origins { get; } =
    [
        new("Client and broker", null),
        new("Toolkit client", MessageOrigin.Client),
        new("Embedded broker", MessageOrigin.Broker),
    ];

    /// <summary>Gets the groups of exchanges offered by the filter.</summary>
    public IReadOnlyList<SelectorItem<ExchangeSelection>> Selections { get; } =
    [
        new("Open and with findings", ExchangeSelection.Findings),
        new("All exchanges", ExchangeSelection.All),
        new("Open", ExchangeSelection.Open),
        new("Slow", ExchangeSelection.Slow),
        new("Duplicate", ExchangeSelection.Duplicate),
        new("Refused or limited", ExchangeSelection.Refused),
        new("Interrupted or unmatched", ExchangeSelection.Incomplete),
    ];

    /// <summary>Gets the exchange whose details are shown. It stays readable after the exchange has left the table.</summary>
    public ExchangeRow? Details => _selection.Selected;

    /// <summary>Gets or sets the exchange selected in the table.</summary>
    public ExchangeRow? SelectedExchange
    {
        get => _selection.InTable;
        set
        {
            if (_selection.Select(value))
            {
                ShowSelection();
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscriptions.Dispose();
        _broker.Dispose();
        _refresh.Dispose();
    }

    /// <summary>Forgets the ended exchanges and the statistics.</summary>
    [ReactiveCommand]
    private void Clear()
    {
        _tracker.Clear();
        _selection.Clear();
        Refresh();
    }

    /// <summary>Saves the listed exchanges.</summary>
    /// <param name="storage">Shows the file dialog.</param>
    /// <returns>A task that completes when the export has ended.</returns>
    [ReactiveCommand]
    private Task ExportAsync(IStorageProvider storage)
    {
        ExchangeRow[] rows = [.. Exchanges];
        Array.Reverse(rows);
        return _context.ExportAsync(storage, "exchanges", ExchangeTable.Create(rows));
    }

    /// <summary>Observes the clients that leave a broker without a DISCONNECT packet.</summary>
    /// <param name="broker">The running broker, or null when it has stopped.</param>
    private void Follow(EmbeddedBroker? broker)
    {
        _broker.Disposable = broker?.Server.ClientDisconnected().SubscribePrimitives(args => Interrupt(MessageOrigin.Broker, args.ClientId));
        if (broker is null)
        {
            Interrupt(MessageOrigin.Broker, null);
        }
    }

    /// <summary>Ends the open exchanges of a connection.</summary>
    /// <param name="origin">The connection end that observes the packets.</param>
    /// <param name="clientId">The client identifier, or null for all connections.</param>
    private void Interrupt(MessageOrigin origin, string? clientId)
    {
        _tracker.Interrupt(origin, clientId, _context.TimeProvider.GetLocalNow());
        _refresh.Request();
    }

    /// <summary>Applies a changed filter or limit.</summary>
    /// <param name="property">The changed property.</param>
    private void OnChanged(string? property)
    {
        switch (property)
        {
            case nameof(SearchText) or nameof(SelectedSelection) or nameof(SelectedOrigin):
                {
                    Show();
                    break;
                }

            case nameof(SlowMilliseconds):
                {
                    _tracker.SetSlowLimit(TimeSpan.FromMilliseconds(SlowMilliseconds));
                    Refresh();
                    break;
                }
        }
    }

    /// <summary>Reads the state of the tracker.</summary>
    private void Refresh()
    {
        _report = _tracker.CreateReport(_context.TimeProvider.GetLocalNow());
        Statistics = _report.Summaries;
        Show();
        if (_report.Open > 0)
        {
            _refresh.Request();
        }
    }

    /// <summary>Shows the exchanges that match the filter.</summary>
    private void Show()
    {
        var filter = new ExchangeFilter(SearchText, SelectedSelection?.Value ?? ExchangeSelection.Findings, SelectedOrigin?.Value);
        List<ExchangeRow> rows = [];
        foreach (var row in _report.Rows)
        {
            if (filter.Matches(row))
            {
                rows.Add(row);
            }
        }

        _selection.Change(() => Exchanges.ReplaceAll(rows), selected => rows.Find(row => row.Id == selected.Id));
        ShowSelection();
        Summarize();
    }

    /// <summary>Updates the details and the row selected in the table.</summary>
    private void ShowSelection()
    {
        this.RaisePropertyChanged(nameof(Details));
        this.RaisePropertyChanged(nameof(SelectedExchange));
    }

    /// <summary>Describes how many exchanges are listed and how many are missing.</summary>
    private void Summarize()
    {
        var text = string.Create(CultureInfo.CurrentCulture, $"{Exchanges.Count:N0} listed, {_report.Open:N0} open.");
        if (_report.Removed > 0)
        {
            text += string.Create(CultureInfo.CurrentCulture, $" {_report.Removed:N0} older exchanges with findings were removed.");
        }

        if (_report.Ignored > 0)
        {
            text += string.Create(CultureInfo.CurrentCulture, $" {_report.Ignored:N0} requests were not followed, because too many are open.");
        }

        Summary = text;
    }
}
