// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Contains the subscription changes of one synchronization.</summary>
/// <param name="Subscriptions">The filters to subscribe.</param>
/// <param name="Unsubscriptions">The filters to unsubscribe.</param>
internal readonly record struct PendingSubscriptionChanges(
    List<SubscriptionChange> Subscriptions,
    List<SubscriptionChange> Unsubscriptions)
{
    /// <summary>Gets a value indicating whether nothing changed.</summary>
    internal bool IsEmpty => Subscriptions.Count == 0 && Unsubscriptions.Count == 0;
}
