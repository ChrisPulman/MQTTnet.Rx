// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using Avalonia.Platform.Storage;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Packets;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Lists the control packets of the client and of the embedded broker.</summary>
internal sealed partial class PacketMonitorViewModel : ViewModelBase, IDisposable
{
    /// <summary>The number of kept packets.</summary>
    internal const int Capacity = 5_000;

    /// <summary>The time between two updates of the table.</summary>
    internal static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Stores the packets that the table does not contain yet.</summary>
    private readonly PendingItems<PacketEntry> _pending = new(Capacity);

    /// <summary>Limits how often the table changes.</summary>
    private readonly RefreshTimer _refresh;

    /// <summary>Stores the rows of the table.</summary>
    private readonly FilteredRows<PacketEntry> _rows = new(Capacity);

    /// <summary>Stores the resources of this view model.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Counts packets that arrived faster than the table could take them, or while it was paused.</summary>
    private long _dropped;

    /// <summary>Stores the values of the selected packet.</summary>
    [Reactive]
    private IReadOnlyList<PacketField> _fields = [];

    /// <summary>Stores the bytes of the selected packet as hexadecimal text.</summary>
    [Reactive]
    private string _hexView = string.Empty;

    /// <summary>Stores whether only packets that report a failure are shown.</summary>
    [Reactive]
    private bool _isFailureRequired;

    /// <summary>Stores whether the table is paused.</summary>
    [Reactive]
    private bool _isPaused;

    /// <summary>Stores the payload of the selected message as text.</summary>
    [Reactive]
    private string _payloadText = string.Empty;

    /// <summary>Stores the text to find.</summary>
    [Reactive]
    private string _searchText = string.Empty;

    /// <summary>Stores the selected packet types.</summary>
    [Reactive]
    private SelectorItem<PacketGroup>? _selectedGroup;

    /// <summary>Stores the selected observer.</summary>
    [Reactive]
    private SelectorItem<MessageOrigin?>? _selectedOrigin;

    /// <summary>Stores the number of shown, kept and removed packets.</summary>
    [Reactive]
    private string _summary = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="PacketMonitorViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal PacketMonitorViewModel(ToolkitContext context)
    {
        _context = context;
        _selectedGroup = Groups[0];
        _selectedOrigin = Origins[0];
        _refresh = new(context.TimeProvider, context.Ui, RefreshInterval, Refresh);
        _subscriptions.Add(context.PacketFeed.Packets.SubscribePrimitives(entry =>
        {
            _pending.Add(entry);
            _refresh.Request();
        }));
        PropertyChanged += (_, change) => OnChanged(change.PropertyName);
        Summarize();
    }

    /// <summary>Gets the packet types offered by the filter.</summary>
    public IReadOnlyList<SelectorItem<PacketGroup>> Groups { get; } =
    [
        new("All packets", PacketGroup.All),
        new("Connection", PacketGroup.Connection),
        new("Messages", PacketGroup.Messages),
        new("Acknowledgements", PacketGroup.Acknowledgements),
        new("Subscriptions", PacketGroup.Subscriptions),
        new("Keep alive", PacketGroup.KeepAlive),
    ];

    /// <summary>Gets the observers offered by the filter.</summary>
    public IReadOnlyList<SelectorItem<MessageOrigin?>> Origins { get; } =
    [
        new("Client and broker", null),
        new("Toolkit client", MessageOrigin.Client),
        new("Embedded broker", MessageOrigin.Broker),
    ];

    /// <summary>Gets the shown packets, starting with the newest.</summary>
    public RowCollection<PacketEntry> Packets => _rows.Visible;

    /// <summary>Gets or sets the selected packet.</summary>
    public PacketEntry? SelectedPacket
    {
        get => _rows.Selection.InTable;
        set
        {
            if (_rows.Selection.Select(value))
            {
                ShowSelection();
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscriptions.Dispose();
        _refresh.Dispose();
    }

    /// <summary>Removes every packet.</summary>
    [ReactiveCommand]
    private void Clear()
    {
        _ = _pending.Take(out _);
        _rows.Clear();
        _dropped = 0;
        ShowSelection();
        Summarize();
    }

    /// <summary>Saves the shown packets, starting with the oldest.</summary>
    /// <param name="storage">Shows the file dialog.</param>
    /// <returns>A task that completes when the export has ended.</returns>
    [ReactiveCommand]
    private Task ExportAsync(IStorageProvider storage)
    {
        PacketEntry[] entries = [.. Packets];
        Array.Reverse(entries);
        return _context.ExportAsync(storage, "packets", PacketTable.Create(entries));
    }

    /// <summary>Applies a changed filter or the end of a pause.</summary>
    /// <param name="property">The changed property.</param>
    private void OnChanged(string? property)
    {
        switch (property)
        {
            case nameof(SearchText) or nameof(SelectedGroup) or nameof(SelectedOrigin) or nameof(IsFailureRequired):
                {
                    var filter = new PacketFilter(SearchText, SelectedGroup?.Value ?? PacketGroup.All, SelectedOrigin?.Value, IsFailureRequired);
                    _rows.Filter(filter.Matches);
                    this.RaisePropertyChanged(nameof(SelectedPacket));
                    Summarize();
                    break;
                }

            case nameof(IsPaused):
                {
                    Refresh();
                    break;
                }
        }
    }

    /// <summary>Shows the packets that arrived since the last update, unless the table is paused.</summary>
    private void Refresh()
    {
        if (!IsPaused)
        {
            var packets = _pending.Take(out var dropped);
            _dropped += dropped;
            _rows.Add(packets);
            this.RaisePropertyChanged(nameof(SelectedPacket));
        }

        Summarize();
    }

    /// <summary>Describes how many packets are shown and how many are missing.</summary>
    private void Summarize()
    {
        var text = string.Create(CultureInfo.CurrentCulture, $"{Packets.Count:N0} of {_rows.Count:N0} packets shown.");
        var removed = _rows.Removed + _dropped;
        if (removed > 0)
        {
            text += string.Create(CultureInfo.CurrentCulture, $" {removed:N0} older packets were removed.");
        }

        if (IsPaused)
        {
            text += string.Create(CultureInfo.CurrentCulture, $" Paused, {_pending.Count:N0} new packets are waiting.");
        }

        Summary = text;
    }

    /// <summary>Shows the content of the selected packet, which stays readable after the packet has left the table.</summary>
    private void ShowSelection()
    {
        var packet = _rows.Selection.Selected;
        Fields = packet is null ? [] : PacketDetails.GetFields(packet);
        PayloadText = packet is null ? string.Empty : PacketDetails.GetPayloadText(packet);
        HexView = packet is null ? string.Empty : PacketDetails.GetHexView(packet);
        this.RaisePropertyChanged(nameof(SelectedPacket));
    }
}
