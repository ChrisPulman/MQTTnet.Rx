// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Defines which network interfaces the embedded broker listens on.</summary>
internal enum BrokerBindScope
{
    /// <summary>Only clients on this computer can connect.</summary>
    Loopback = 0,

    /// <summary>Clients on every connected network can connect.</summary>
    AllInterfaces = 1,
}
