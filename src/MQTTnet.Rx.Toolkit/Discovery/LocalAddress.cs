// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Describes an address of this computer.</summary>
/// <param name="Address">The address.</param>
/// <param name="PrefixLength">The number of bits that identify the subnet.</param>
internal sealed record LocalAddress(IPAddress Address, int PrefixLength)
{
    /// <summary>The number of bits in an IPv4 address.</summary>
    private const int AddressBits = 32;

    /// <summary>Lists the addresses of all network interfaces.</summary>
    /// <returns>The addresses.</returns>
    internal static List<LocalAddress> FindAll()
    {
        List<LocalAddress> addresses = [];
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            foreach (var unicast in network.GetIPProperties().UnicastAddresses)
            {
                addresses.Add(new(unicast.Address, unicast.PrefixLength));
            }
        }

        return addresses;
    }

    /// <summary>Selects the IPv4 addresses of network connections.</summary>
    /// <param name="addresses">The addresses of this computer.</param>
    /// <returns>The IPv4 addresses without the loopback address.</returns>
    internal static List<IPAddress> GetNetworkAddresses(List<LocalAddress> addresses)
    {
        List<IPAddress> selected = [];
        foreach (var item in addresses)
        {
            if (item.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(item.Address))
            {
                selected.Add(item.Address);
            }
        }

        return selected;
    }

    /// <summary>Lists the private subnets of this computer. Of a large subnet, only the part around the own address is listed.</summary>
    /// <param name="addresses">The addresses of this computer.</param>
    /// <returns>The subnets, such as 192.168.1.0/24.</returns>
    internal static List<string> GetSubnets(List<LocalAddress> addresses)
    {
        List<string> subnets = [];
        foreach (var item in addresses)
        {
            if (!HostList.IsScannable(item.Address) || IPAddress.IsLoopback(item.Address))
            {
                continue;
            }

            var prefix = Math.Max(item.PrefixLength, HostList.ShortestPrefix);
            var bytes = item.Address.GetAddressBytes();
            bytes[^1] &= (byte)(byte.MaxValue << (AddressBits - prefix));
            var subnet = $"{new IPAddress(bytes)}/{prefix}";
            if (!subnets.Contains(subnet))
            {
                subnets.Add(subnet);
            }
        }

        return subnets;
    }
}
