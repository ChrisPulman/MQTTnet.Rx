// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Lists the subscriptions of the current session and removes them on request.</summary>
internal sealed class SubscriptionListViewModel : ViewModelBase, IDisposable
{
    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Stores the session subscriptions.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Tracks whether an update of the message counts is already queued.</summary>
    private int _isRefreshQueued;

    /// <summary>Initializes a new instance of the <see cref="SubscriptionListViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal SubscriptionListViewModel(ToolkitContext context)
    {
        _context = context;
        _subscriptions.Add(context.Session.Subscriptions.Changes.SubscribePrimitives(entries => context.Ui.Post(() => Show(entries))));
        _subscriptions.Add(context.Session.Messages.SubscribePrimitives(OnMessage));
    }

    /// <summary>Gets one row per subscription.</summary>
    public ObservableCollection<SubscriptionRowViewModel> Rows { get; } = [];

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Queues one update of the counts for any number of messages.</summary>
    /// <param name="message">The observed message.</param>
    private void OnMessage(ObservedMessage message)
    {
        if (message.Origin != MessageOrigin.Client || Interlocked.Exchange(ref _isRefreshQueued, 1) != 0)
        {
            return;
        }

        _context.Ui.Enqueue(() =>
        {
            _ = Interlocked.Exchange(ref _isRefreshQueued, 0);
            foreach (var row in Rows)
            {
                row.Refresh();
            }
        });
    }

    /// <summary>Unsubscribes from a filter.</summary>
    /// <param name="topicFilter">The topic filter.</param>
    /// <returns>The asynchronous operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task RemoveAsync(string topicFilter) =>
        _context.Operations.RunAsync("Unsubscribe", cancellationToken => _context.Session.UnsubscribeAsync(topicFilter, cancellationToken));

    /// <summary>Replaces the rows.</summary>
    /// <param name="entries">The current subscriptions.</param>
    private void Show(IReadOnlyList<SubscriptionEntry> entries)
    {
        Rows.Clear();
        foreach (var entry in entries)
        {
            Rows.Add(new(entry, RemoveAsync));
        }
    }
}
