// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Defines why a queued message was dropped without delivery.</summary>
public enum ApplicationMessageSkipReason
{
    /// <summary>The queue was full.</summary>
    QueueFull = 0,

    /// <summary>A publish interceptor rejected the message.</summary>
    Vetoed = 1,

    /// <summary>The message expiry interval passed while the message was queued.</summary>
    Expired = 2,

    /// <summary>The message cannot be sent, was refused, or failed too often.</summary>
    Undeliverable = 3,
}
