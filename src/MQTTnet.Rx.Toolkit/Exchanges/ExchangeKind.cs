// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Defines what a sequence of request and answer packets does.</summary>
internal enum ExchangeKind
{
    /// <summary>A client opens a connection.</summary>
    Connect = 0,

    /// <summary>A message is delivered at least once.</summary>
    MessageQoS1 = 1,

    /// <summary>A message is delivered exactly once.</summary>
    MessageQoS2 = 2,

    /// <summary>A client adds subscriptions.</summary>
    Subscribe = 3,

    /// <summary>A client removes subscriptions.</summary>
    Unsubscribe = 4,

    /// <summary>A client checks that the connection works.</summary>
    KeepAlive = 5,

    /// <summary>A message is delivered at most once. There is no answer, so only messages that arrive twice are listed.</summary>
    MessageQoS0 = 6,

    /// <summary>One side ends the connection. There is no answer.</summary>
    Disconnect = 7,
}
