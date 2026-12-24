// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Finds out which addresses a listener can use on this machine.</summary>
internal static class ListenerProbe
{
    /// <summary>Determines whether a listener can be bound to an address.</summary>
    /// <param name="address">The local address.</param>
    /// <returns><see langword="true"/> when the address is usable.</returns>
    /// <remarks>
    /// <see cref="Socket.OSSupportsIPv6"/> only reports whether the protocol is installed. A machine whose network
    /// interfaces have IPv6 turned off still cannot bind the IPv6 loopback address.
    /// </remarks>
    internal static bool CanBind(IPAddress address)
    {
        try
        {
            using var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            socket.Bind(new IPEndPoint(address, IPEndPoint.MinPort));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
