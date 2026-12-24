// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Defines the states of a requested subscription.</summary>
internal enum SubscriptionState
{
    /// <summary>The broker granted the subscription.</summary>
    Active = 0,

    /// <summary>The connection was lost and the subscription waits for a reconnect.</summary>
    Suspended = 1,

    /// <summary>The broker refused the subscription.</summary>
    Refused = 2,
}
