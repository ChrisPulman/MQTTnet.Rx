// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Requests and removes subscriptions.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Stores the editable MQTT subscription options.</summary>
    [Reactive]
    private SubscriptionViewModel _subscription = new();

    /// <summary>Gets the subscriptions of the current session.</summary>
    public SubscriptionListViewModel SubscriptionList { get; } = context.Own(new SubscriptionListViewModel(context));

    /// <summary>Adds an editable MQTT subscribe user property row.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [ReactiveCommand]
    private void AddSubscribeUserProperty() => Subscription.UserProperties.Add(new());

    /// <summary>Copies the subscriptions requested after a connect: the edited filter and every dashboard topic.</summary>
    /// <returns>The subscriptions.</returns>
    private List<SubscriptionRequest> CollectSubscriptions()
    {
        List<SubscriptionRequest> subscriptions = [];
        if (Connection.SubscribeOnConnect)
        {
            subscriptions.Add(Subscription.ToRequest());
        }

        foreach (var tile in DashboardTiles)
        {
            subscriptions.Add(Subscription.ToRequest(tile.Topic));
        }

        return subscriptions;
    }

    /// <summary>Removes an MQTT subscribe user property row.</summary>
    /// <param name="property">The row to remove.</param>
    [ReactiveCommand]
    private void RemoveSubscribeUserProperty(UserPropertyViewModel property) =>
        _ = Subscription.UserProperties.Remove(property);

    /// <summary>Requests each subscription. A failure is logged and does not stop the others.</summary>
    /// <param name="subscriptions">The subscriptions.</param>
    /// <param name="cancellationToken">Cancels the remaining requests.</param>
    /// <returns>The number of failed subscriptions.</returns>
    private async Task<int> SubscribeAllAsync(List<SubscriptionRequest> subscriptions, CancellationToken cancellationToken)
    {
        var failures = 0;
        foreach (var subscription in subscriptions)
        {
            try
            {
                _ = await _context.Session.SubscribeAsync(subscription, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                failures++;
                Operations.WriteFailure("Subscribe", exception);
            }
        }

        return failures;
    }

    /// <summary>Subscribes with the current subscription options.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task SubscribeAsync() => Operations.RunAsync(
        "Subscribe",
        cancellationToken => _context.Session.SubscribeAsync(Subscription.ToRequest(), cancellationToken));

    /// <summary>Unsubscribes the current topic filter.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task UnsubscribeAsync() => Operations.RunAsync(
        "Unsubscribe",
        cancellationToken => _context.Session.UnsubscribeAsync(Subscription.TopicFilter, cancellationToken));
}
