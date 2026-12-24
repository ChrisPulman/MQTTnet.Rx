// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Defines what happens to a queued message after an attempt to publish it.</summary>
internal enum PublishOutcome
{
    /// <summary>The server accepted the message.</summary>
    Delivered = 0,

    /// <summary>An interceptor rejected the message.</summary>
    Vetoed = 1,

    /// <summary>The message expired in the queue.</summary>
    Expired = 2,

    /// <summary>The message is dropped because another attempt is useless or not allowed.</summary>
    Undeliverable = 3,

    /// <summary>The message stays in the queue and the attempt counts.</summary>
    Failed = 4,

    /// <summary>The message stays in the queue because it was not sent.</summary>
    NotSent = 5,
}
