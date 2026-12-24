// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Describes a subscription requested during the current session and counts the messages that match it.</summary>
/// <param name="request">The requested options.</param>
internal sealed class SubscriptionEntry(SubscriptionRequest request)
{
    /// <summary>Stores the number of matching messages.</summary>
    private long _matchedMessages;

    /// <summary>Gets the requested options.</summary>
    public SubscriptionRequest Request { get; } = request;

    /// <summary>Gets the code returned by the broker.</summary>
    public MqttClientSubscribeResultCode ResultCode { get; internal set; }

    /// <summary>Gets the state of the subscription.</summary>
    public SubscriptionState State { get; internal set; }

    /// <summary>Gets the number of received messages that match the filter.</summary>
    public long MatchedMessages => Interlocked.Read(ref _matchedMessages);

    /// <summary>Counts one matching message.</summary>
    internal void CountMessage() => _ = Interlocked.Increment(ref _matchedMessages);
}
