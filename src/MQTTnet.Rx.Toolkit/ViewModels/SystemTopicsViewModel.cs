// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.SystemTopics;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows the metrics that the connected broker publishes on its system topics.</summary>
internal sealed partial class SystemTopicsViewModel : ViewModelBase, IDisposable
{
    /// <summary>The topic filter of all system topics.</summary>
    internal const string TopicFilter = "$SYS/#";

    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Stores the values.</summary>
    private readonly SystemTopicStore _store = new();

    /// <summary>Stores the session subscriptions.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Stores the filter of the table.</summary>
    [Reactive]
    private string _filter = string.Empty;

    /// <summary>Stores whether the client is connected.</summary>
    [Reactive]
    private bool _isConnected;

    /// <summary>Tracks whether an update of the table is already queued.</summary>
    private int _isRefreshQueued;

    /// <summary>Stores whether the broker granted the subscription.</summary>
    [Reactive]
    private bool _isSubscribed;

    /// <summary>Stores the explanation of the current state.</summary>
    [Reactive]
    private string _state = string.Empty;

    /// <summary>Stores the subscription to the system topics, or null.</summary>
    private SubscriptionEntry? _subscription;

    /// <summary>Initializes a new instance of the <see cref="SystemTopicsViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal SystemTopicsViewModel(ToolkitContext context)
    {
        _context = context;
        PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(Filter))
            {
                Refresh();
            }
        };
        _subscriptions.Add(context.Session.Connection.SubscribePrimitives(change => context.Ui.Post(() => ShowConnection(change))));
        _subscriptions.Add(context.Session.Subscriptions.Changes.SubscribePrimitives(entries => context.Ui.Post(() => ShowSubscription(entries))));
        _subscriptions.Add(context.Session.Messages.SubscribePrimitives(OnMessage));
    }

    /// <summary>Gets the values.</summary>
    public LiveTable<SystemMetric> Metrics { get; } = new(static metric => metric.Topic);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Explains why the table is empty or incomplete.</summary>
    /// <param name="isFull">Whether topics were ignored because of the limit.</param>
    /// <returns>The text.</returns>
    private string DescribeState(bool isFull) => (IsConnected, _subscription) switch
    {
        (false, _) when Metrics.Count == 0 => "Connect to a broker first. Then read the metrics that it publishes below $SYS.",
        (false, _) => "Not connected. The table shows the last known values.",
        (_, null) => "Select \"Read metrics\" to subscribe to $SYS/#.",
        (_, { State: SubscriptionState.Refused } entry) =>
            $"The broker refused $SYS/#: {entry.ResultCode}. The access rules of the broker must allow this user to read $SYS/#.",
        _ when Metrics.Count == 0 =>
            "Subscribed to $SYS/#, but no value has arrived yet. Many brokers send their values only every 10 to 60 seconds. "
            + "A broker without system topics, or one that hides them from this user, sends nothing. "
            + "The embedded broker publishes them when this is selected in its settings.",
        _ when isFull => $"Subscribed to $SYS/#. Only the first {SystemTopicStore.Maximum:N0} topics are shown.",
        _ => "Subscribed to $SYS/#. The column Change shows the difference from the previous value.",
    };

    /// <summary>Stores a value and queues one update of the table for any number of messages.</summary>
    /// <param name="message">The observed message.</param>
    private void OnMessage(ObservedMessage message)
    {
        if (message.Origin != MessageOrigin.Client || !message.Message.Topic.StartsWith(SystemTopicCatalog.Prefix, StringComparison.Ordinal))
        {
            return;
        }

        _store.Record(message.Message);
        if (Interlocked.Exchange(ref _isRefreshQueued, 1) == 0)
        {
            _context.Ui.Enqueue(Refresh);
        }
    }

    /// <summary>Subscribes to the system topics.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ReadAsync() => _context.Operations.RunAsync(
        "Read broker metrics",
        cancellationToken => _context.Session.SubscribeAsync(new(TopicFilter, MqttQualityOfServiceLevel.AtMostOnce), cancellationToken));

    /// <summary>Shows the stored values.</summary>
    private void Refresh()
    {
        _ = Interlocked.Exchange(ref _isRefreshQueued, 0);
        var (metrics, total, isFull) = _store.Capture(Filter.Trim());
        Metrics.Show(metrics, total, metrics.Count == total ? string.Empty : $"{metrics.Count:N0} of {total:N0} values match the filter.");
        State = DescribeState(isFull);
    }

    /// <summary>Shows a connection change. The values belong to one broker, so a new connection of the user starts with an empty table.</summary>
    /// <param name="change">The connection change.</param>
    private void ShowConnection(ConnectionEvent change)
    {
        IsConnected = change.State == ConnectionState.Connected;
        if (change is { State: ConnectionState.Connecting, Attempt: 0 })
        {
            _store.Clear();
        }

        Refresh();
    }

    /// <summary>Shows whether the broker granted the subscription.</summary>
    /// <param name="entries">The current subscriptions.</param>
    private void ShowSubscription(IReadOnlyList<SubscriptionEntry> entries)
    {
        _subscription = null;
        foreach (var entry in entries)
        {
            if (string.Equals(entry.Request.TopicFilter, TopicFilter, StringComparison.Ordinal))
            {
                _subscription = entry;
            }
        }

        IsSubscribed = _subscription is { State: not SubscriptionState.Refused };
        Refresh();
    }

    /// <summary>Unsubscribes from the system topics.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task StopAsync() => _context.Operations.RunAsync(
        "Stop reading broker metrics",
        cancellationToken => _context.Session.UnsubscribeAsync(TopicFilter, cancellationToken));
}
