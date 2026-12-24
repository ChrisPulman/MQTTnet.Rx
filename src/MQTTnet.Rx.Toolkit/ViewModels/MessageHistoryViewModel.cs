// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Monitoring;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>
/// Records every observed message and lists the ones selected by a filter. Recording runs on the session's threads and does not depend on
/// the window, so heavy traffic loses no message before the history is full. All other members must be used on the UI thread.
/// </summary>
internal sealed partial class MessageHistoryViewModel : ViewModelBase, IDisposable
{
    /// <summary>The number of rows that are inserted or removed one by one. More rows are changed with one replacement of the list.</summary>
    internal const int MaximumInserts = 50;

    /// <summary>The smallest number of messages that can be kept.</summary>
    private const int MinimumCapacity = 100;

    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Stores the recorded messages.</summary>
    private readonly MessageStore _store = new(MessageStore.DefaultMaximumBytes);

    /// <summary>Stores the subscription to the session.</summary>
    private readonly IDisposable _subscription;

    /// <summary>Stores the current filter.</summary>
    private MessageFilter _filter = MessageFilter.None;

    /// <summary>Stores the messages shown while the list is paused, or null.</summary>
    private IReadOnlyList<StoredMessage>? _paused;

    /// <summary>Stores the opened capture, or null.</summary>
    private MessageCapture? _capture;

    /// <summary>Stores the number of the newest message known to the list.</summary>
    private long _lastNumber;

    /// <summary>Stores the selected message.</summary>
    private StoredMessage? _selected;

    /// <summary>Stores how many messages are shown and kept.</summary>
    [Reactive]
    private string _summary = string.Empty;

    /// <summary>Stores why the list shows no live traffic, or an empty text.</summary>
    [Reactive]
    private string _sourceNote = string.Empty;

    /// <summary>Stores why the list is empty, or an empty text.</summary>
    [Reactive]
    private string _emptyNote = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="MessageHistoryViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal MessageHistoryViewModel(ToolkitContext context)
    {
        _context = context;
        Replay = new(context);
        _subscription = context.Session.Messages.SubscribePrimitives(_store.Add);
        Filter.PropertyChanged += OnFilterChanged;
        Rebuild();
    }

    /// <summary>Gets or sets the largest number of recorded messages.</summary>
    public int Capacity
    {
        get => _store.Capacity;
        set
        {
            _store.Capacity = Math.Clamp(value, MinimumCapacity, MessageStore.MaximumCapacity);
            this.RaisePropertyChanged();
            Refresh();
        }
    }

    /// <summary>Gets the content of the message selected last.</summary>
    public MessageDetailsViewModel Details { get; } = new();

    /// <summary>Gets the filter editors.</summary>
    public MessageFilterViewModel Filter { get; } = new();

    /// <summary>Gets a value indicating whether the list shows a capture instead of the recorded messages.</summary>
    public bool IsCaptureOpen => _capture is not null;

    /// <summary>Gets or sets a value indicating whether the list is frozen. New messages are still recorded and counted.</summary>
    public bool IsPaused
    {
        get => _paused is not null;
        set
        {
            if (value == IsPaused)
            {
                return;
            }

            var batch = _store.ReadAfter(0);
            _paused = value ? batch.Messages : null;
            _lastNumber = batch.FirstNumber + batch.Count - 1;
            this.RaisePropertyChanged();
            Rebuild();
        }
    }

    /// <summary>Gets the largest number of messages that can be recorded.</summary>
    public int MaximumCapacity { get; } = MessageStore.MaximumCapacity;

    /// <summary>Gets the replay of the opened capture.</summary>
    public ReplayViewModel Replay { get; }

    /// <summary>Gets the listed messages, starting with the newest.</summary>
    public RowCollection<StoredMessage> Rows { get; } = [];

    /// <summary>Gets or sets the selected message. Its content stays visible after the message has left the list.</summary>
    public StoredMessage? Selected
    {
        get => _selected;
        set
        {
            _ = this.RaiseAndSetIfChanged(ref _selected, value);
            if (value is not null)
            {
                Details.Show(value);
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscription.Dispose();
        Replay.Dispose();
    }

    /// <summary>Removes the recorded messages. An opened capture stays open.</summary>
    [ReactiveCommand]
    internal void Clear()
    {
        _store.Clear();
        _paused = _paused is null ? null : [];
        Selected = null;
        Details.Show(null);
        Rebuild();
    }

    /// <summary>Shows the messages that arrived since the last call. The visible view calls it several times per second.</summary>
    internal void Refresh()
    {
        Replay.Refresh();
        if ((_capture?.Messages ?? _paused) is not null)
        {
            ShowTexts(_store.ReadAfter(long.MaxValue));
            return;
        }

        var batch = _store.ReadAfter(_lastNumber);
        var added = Select(batch.Messages);
        if (added.Count > MaximumInserts || (Rows.Count > MaximumInserts && Rows[^MaximumInserts].Number < batch.FirstNumber))
        {
            Rebuild();
            return;
        }

        _lastNumber = batch.FirstNumber + batch.Count - 1;
        for (var index = added.Count - 1; index >= 0; index--)
        {
            Rows.Insert(0, added[index]);
        }

        ClearSelectionUnless(message => message.Number >= batch.FirstNumber);
        while (Rows.Count > 0 && Rows[^1].Number < batch.FirstNumber)
        {
            Rows.RemoveAt(Rows.Count - 1);
        }

        ShowTexts(batch);
    }

    /// <summary>Clears every condition of the filter.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ClearFilter() => Filter.Reset();

    /// <summary>
    /// Clears the selection before the selected message leaves the list. The table would otherwise select another message on its own.
    /// </summary>
    /// <param name="isListed">Whether the selected message stays in the list.</param>
    private void ClearSelectionUnless(Func<StoredMessage, bool> isListed)
    {
        if (Selected is { } selected && !isListed(selected))
        {
            Selected = null;
        }
    }

    /// <summary>Applies a changed filter.</summary>
    /// <param name="sender">The filter.</param>
    /// <param name="change">The changed editor.</param>
    private void OnFilterChanged(object? sender, PropertyChangedEventArgs change)
    {
        _filter = Filter.Build();
        Rebuild();
    }

    /// <summary>Lists every message selected by the filter again.</summary>
    private void Rebuild()
    {
        var batch = _store.ReadAfter(0);
        var source = _capture?.Messages ?? _paused;
        if (source is null)
        {
            _lastNumber = batch.FirstNumber + batch.Count - 1;
        }

        var rows = Select(source ?? batch.Messages);
        ClearSelectionUnless(rows.Contains);
        Rows.ReplaceAll(rows);
        ShowTexts(batch);
    }

    /// <summary>Applies the filter.</summary>
    /// <param name="messages">The messages, starting with the oldest.</param>
    /// <returns>The selected messages, starting with the newest.</returns>
    private List<StoredMessage> Select(IReadOnlyList<StoredMessage> messages)
    {
        List<StoredMessage> selected = [];
        for (var index = messages.Count - 1; index >= 0; index--)
        {
            if (_filter.Matches(messages[index]))
            {
                selected.Add(messages[index]);
            }
        }

        return selected;
    }

    /// <summary>Describes the state of the list.</summary>
    /// <param name="batch">The state of the recorded messages.</param>
    private void ShowTexts(MessageBatch batch)
    {
        var newest = batch.FirstNumber + batch.Count - 1;
        var available = _capture?.Messages.Count ?? _paused?.Count ?? batch.Count;
        var removed = batch.TotalCount - batch.Count;
        Summary = removed == 0 || IsPaused || IsCaptureOpen
            ? $"{Rows.Count:N0} of {available:N0} messages shown"
            : $"{Rows.Count:N0} of {available:N0} messages shown. {batch.TotalCount:N0} were received, and the oldest {removed:N0} were removed.";
        SourceNote = (_capture, _paused) switch
        {
            ({ } capture, _) => DescribeCapture(capture),
            (_, not null) => $"The list is paused. New messages recorded since then: {newest - _lastNumber:N0}.",
            _ => string.Empty,
        };
        EmptyNote = DescribeEmptyList(available);
    }

    /// <summary>Explains an empty list.</summary>
    /// <param name="available">The number of messages before the filter.</param>
    /// <returns>The explanation, or an empty text when messages are listed.</returns>
    private string DescribeEmptyList(int available)
    {
        if (Rows.Count > 0)
        {
            return string.Empty;
        }

        if (!_filter.Topic.IsValid)
        {
            return "The topic filter is not valid. The wildcards + and # must fill a whole level, and # must be the last level.";
        }

        return available > 0 ? "No message matches the filter." : "No messages yet. Connect and subscribe to a topic filter, or open a capture.";
    }
}
