// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Defines the groups of packet types offered by the packet filter.</summary>
internal enum PacketGroup
{
    /// <summary>Every packet.</summary>
    All = 0,

    /// <summary>The packets that open, authenticate and close a connection.</summary>
    Connection = 1,

    /// <summary>The published messages.</summary>
    Messages = 2,

    /// <summary>The packets that acknowledge messages.</summary>
    Acknowledgements = 3,

    /// <summary>The packets that add and remove subscriptions, with their answers.</summary>
    Subscriptions = 4,

    /// <summary>The packets that keep an idle connection open.</summary>
    KeepAlive = 5,
}
