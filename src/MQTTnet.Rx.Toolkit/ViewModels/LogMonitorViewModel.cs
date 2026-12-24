// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Specialized;
using System.Globalization;
using Avalonia.Platform.Storage;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows the log entries that match a filter and selects which messages of MQTTnet are recorded. Members must be used on the UI thread.</summary>
internal sealed partial class LogMonitorViewModel : ViewModelBase
{
    /// <summary>The MQTTnet messages that are written to the log after the start.</summary>
    private static readonly Choice<LibraryLogLevel> DefaultLibraryLevel = new("Warnings and errors", LibraryLogLevel.Warning);

    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Stores all kept entries, starting with the newest.</summary>
    private readonly LogViewModel _log;

    /// <summary>Keeps the selected entry while the table changes.</summary>
    private readonly RowSelection<MqttLogEntry> _selection = new();

    /// <summary>Stores the complete text of the selected entry.</summary>
    [Reactive]
    private string _details = string.Empty;

    /// <summary>Stores the text to find.</summary>
    [Reactive]
    private string _searchText = string.Empty;

    /// <summary>Stores the least important level that is shown.</summary>
    [Reactive]
    private Choice<ToolkitLogLevel>? _selectedLevel;

    /// <summary>Stores the MQTTnet messages that are written to the log.</summary>
    [Reactive]
    private Choice<LibraryLogLevel>? _selectedLibraryLevel = DefaultLibraryLevel;

    /// <summary>Stores the number of shown, kept and removed entries.</summary>
    [Reactive]
    private string _summary = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="LogMonitorViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal LogMonitorViewModel(ToolkitContext context)
    {
        _context = context;
        _log = context.Log;
        _selectedLevel = Levels[0];
        context.Session.LibraryLogLevel = DefaultLibraryLevel.Value;
        _log.Entries.CollectionChanged += (_, change) => Update(() => Show(change));
        PropertyChanged += (_, change) => OnChanged(change.PropertyName);
        Update(ShowAll);
    }

    /// <summary>Gets the levels offered by the filter.</summary>
    public IReadOnlyList<Choice<ToolkitLogLevel>> Levels { get; } =
    [
        new("All levels", ToolkitLogLevel.Trace),
        new("Info and higher", ToolkitLogLevel.Info),
        new("Warnings and errors", ToolkitLogLevel.Warning),
        new("Errors only", ToolkitLogLevel.Error),
    ];

    /// <summary>Gets the selections for the messages of MQTTnet.</summary>
    public IReadOnlyList<Choice<LibraryLogLevel>> LibraryLevels { get; } =
    [
        new("Off", LibraryLogLevel.Off),
        new("Errors only", LibraryLogLevel.Error),
        DefaultLibraryLevel,
        new("Info and higher", LibraryLogLevel.Information),
        new("Everything, with each packet", LibraryLogLevel.Verbose),
    ];

    /// <summary>Gets or sets the selected entry.</summary>
    public MqttLogEntry? SelectedEntry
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

    /// <summary>Gets the entries that match the filter, starting with the newest.</summary>
    public RowCollection<MqttLogEntry> VisibleEntries { get; } = [];

    /// <summary>Removes every entry.</summary>
    [ReactiveCommand]
    private void Clear()
    {
        _selection.Clear();
        _log.Clear();
        ShowSelection();
    }

    /// <summary>Saves the shown entries, starting with the oldest.</summary>
    /// <param name="storage">Shows the file dialog.</param>
    /// <returns>A task that completes when the export has ended.</returns>
    [ReactiveCommand]
    private Task ExportAsync(IStorageProvider storage)
    {
        MqttLogEntry[] entries = [.. VisibleEntries];
        Array.Reverse(entries);
        return _context.ExportAsync(storage, "log", LogTable.Create(entries));
    }

    /// <summary>Determines whether an entry is shown.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns><see langword="true"/> when the entry matches the filter.</returns>
    private bool Matches(MqttLogEntry entry) =>
        entry.Level >= (SelectedLevel?.Value ?? ToolkitLogLevel.Trace) && (string.IsNullOrWhiteSpace(SearchText) || entry.Contains(SearchText.Trim()));

    /// <summary>Applies a changed filter or level.</summary>
    /// <param name="property">The changed property.</param>
    private void OnChanged(string? property)
    {
        switch (property)
        {
            case nameof(SearchText) or nameof(SelectedLevel):
                {
                    Update(ShowAll);
                    break;
                }

            case nameof(SelectedLibraryLevel):
                {
                    _context.Session.LibraryLogLevel = (SelectedLibraryLevel ?? DefaultLibraryLevel).Value;
                    break;
                }
        }
    }

    /// <summary>Applies a change of the kept entries to the table.</summary>
    /// <param name="change">The change.</param>
    private void Show(NotifyCollectionChangedEventArgs change)
    {
        switch (change)
        {
            case { Action: NotifyCollectionChangedAction.Add, NewStartingIndex: 0 }:
                {
                    if (Matches(_log.Entries[0]))
                    {
                        VisibleEntries.Insert(0, _log.Entries[0]);
                    }

                    break;
                }

            case { Action: NotifyCollectionChangedAction.Remove, OldItems: { } removed }:
                {
                    foreach (MqttLogEntry entry in removed)
                    {
                        _ = VisibleEntries.Remove(entry);
                    }

                    break;
                }

            default:
                {
                    ShowAll();
                    break;
                }
        }
    }

    /// <summary>Shows every kept entry that matches the filter.</summary>
    private void ShowAll()
    {
        List<MqttLogEntry> visible = [];
        foreach (var entry in _log.Entries)
        {
            if (Matches(entry))
            {
                visible.Add(entry);
            }
        }

        VisibleEntries.ReplaceAll(visible);
    }

    /// <summary>Shows the complete text of the selected entry, which stays readable after the entry has left the table.</summary>
    private void ShowSelection()
    {
        Details = _selection.Selected?.Describe() ?? string.Empty;
        this.RaisePropertyChanged(nameof(SelectedEntry));
    }

    /// <summary>Describes how many entries are shown and how many are missing.</summary>
    private void Summarize()
    {
        var text = string.Create(CultureInfo.CurrentCulture, $"{VisibleEntries.Count:N0} of {_log.Entries.Count:N0} entries shown.");
        Summary = _log.Removed == 0 ? text : string.Create(CultureInfo.CurrentCulture, $"{text} {_log.Removed:N0} older entries were removed.");
    }

    /// <summary>Changes the table without losing the selection.</summary>
    /// <param name="change">Changes the table.</param>
    private void Update(Action change)
    {
        _selection.Change(change, entry => VisibleEntries.Contains(entry) ? entry : null);
        this.RaisePropertyChanged(nameof(SelectedEntry));
        Summarize();
    }
}
