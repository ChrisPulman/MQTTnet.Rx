// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Defines the problems that the embedded broker reports.</summary>
internal enum BrokerIncidentKind
{
    /// <summary>The broker refused a connection.</summary>
    ConnectionDenied = 0,

    /// <summary>A client was disconnected, because another client connected with the same client identifier.</summary>
    ClientReplaced = 1,

    /// <summary>A message was discarded, because too many messages were waiting for the client.</summary>
    MessageDropped = 2,

    /// <summary>A message was published to a topic without a subscriber.</summary>
    NoSubscriber = 3,
}
