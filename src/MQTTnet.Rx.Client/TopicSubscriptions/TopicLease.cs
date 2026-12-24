// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Represents the use of a topic hub by one topic of a pipeline.</summary>
/// <param name="hub">The hub in use.</param>
/// <param name="request">The requested topic filter.</param>
/// <param name="subscriber">The receiver of the messages.</param>
internal sealed class TopicLease(TopicHub hub, TopicSubscriptionRequest request, ITopicSubscriber subscriber) : IDisposable
{
    /// <summary>Gets the requested topic filter.</summary>
    internal TopicSubscriptionRequest Request { get; } = request;

    /// <summary>Gets the receiver of the messages.</summary>
    internal ITopicSubscriber Subscriber { get; } = subscriber;

    /// <summary>Stops the use of the hub.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => hub.Release(this);
}
