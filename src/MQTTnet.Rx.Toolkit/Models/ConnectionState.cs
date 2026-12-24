// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Defines the connection states of the Toolkit client.</summary>
internal enum ConnectionState
{
    /// <summary>The client is not connected and no attempt is planned.</summary>
    Disconnected = 0,

    /// <summary>The client is waiting for the broker to accept the connection.</summary>
    Connecting = 1,

    /// <summary>The broker accepted the connection.</summary>
    Connected = 2,

    /// <summary>The connection was lost and the next attempt is planned.</summary>
    Reconnecting = 3,
}
