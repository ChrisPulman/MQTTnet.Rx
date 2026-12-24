// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Reads hosts and private subnets entered by the user.</summary>
internal static class HostList
{
    /// <summary>The shortest accepted subnet prefix, which allows 256 addresses.</summary>
    internal const int ShortestPrefix = 24;

    /// <summary>Limits the number of hosts of one scan.</summary>
    internal const int MaximumHosts = 1024;

    /// <summary>The number of bits in an IPv4 address.</summary>
    private const int AddressBits = 32;

    /// <summary>The first prefix of a subnet without a network and a broadcast address.</summary>
    private const int PointToPointPrefix = 31;

    /// <summary>Stores the address ranges that can be scanned as a subnet: private, link-local and loopback.</summary>
    private static readonly IPNetwork[] ScannableRanges =
    [
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("127.0.0.0/8"),
    ];

    /// <summary>Stores the characters between two entries.</summary>
    private static readonly char[] Separators = [',', ';', ' ', '\t', '\r', '\n'];

    /// <summary>Determines whether an address belongs to a range that can be scanned as a subnet.</summary>
    /// <param name="address">The address.</param>
    /// <returns><see langword="true"/> for private, link-local and loopback IPv4 addresses.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsScannable(IPAddress address) => Array.Exists(ScannableRanges, range => range.Contains(address));

    /// <summary>Reads host names, addresses and private subnets.</summary>
    /// <param name="text">The entries, separated by commas, semicolons, spaces or lines.</param>
    /// <returns>The hosts without repetitions.</returns>
    /// <exception cref="FormatException">An entry is invalid, or there are no or too many hosts.</exception>
    internal static List<string> Parse(string text)
    {
        HashSet<string> known = [with(StringComparer.OrdinalIgnoreCase)];
        List<string> hosts = [];
        foreach (var part in Split(text))
        {
            foreach (var host in part.Contains('/', StringComparison.Ordinal) ? ExpandSubnet(part) : [ParseHost(part)])
            {
                if (known.Add(host))
                {
                    hosts.Add(host);
                }
            }
        }

        return hosts.Count is > 0 and <= MaximumHosts
            ? hosts
            : throw new FormatException($"Enter 1 to {MaximumHosts} hosts, for example broker.example, 192.168.1.20 or 192.168.1.0/24.");
    }

    /// <summary>Splits a list into its entries.</summary>
    /// <param name="text">The list.</param>
    /// <returns>The entries.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string[] Split(string text) => text.Split(Separators, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Lists the addresses of a subnet.</summary>
    /// <param name="text">The subnet, such as 192.168.1.0/24.</param>
    /// <returns>The host addresses.</returns>
    /// <exception cref="FormatException">The subnet is invalid, too large or public.</exception>
    private static List<string> ExpandSubnet(string text)
    {
        var separator = text.IndexOf('/', StringComparison.Ordinal);
        if (!IPAddress.TryParse(text.AsSpan(0, separator), out var address)
            || address.AddressFamily != AddressFamily.InterNetwork
            || !int.TryParse(text.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var prefix)
            || prefix is < ShortestPrefix or > AddressBits)
        {
            throw new FormatException($"'{text}' is not a subnet that can be scanned. Use an IPv4 subnet with at most 256 addresses, for example 192.168.1.0/24.");
        }

        if (!IsScannable(address))
        {
            throw new FormatException($"'{text}' is a public subnet. Only private subnets can be scanned. Enter a public broker as a single host.");
        }

        var count = 1 << (AddressBits - prefix);
        var first = BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes()) & ~(uint)(count - 1);
        var reserved = prefix >= PointToPointPrefix ? 0 : 1;
        List<string> hosts = [];
        var bytes = new byte[sizeof(uint)];
        for (var index = reserved; index < count - reserved; index++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(bytes, first + (uint)index);
            hosts.Add(new IPAddress(bytes).ToString());
        }

        return hosts;
    }

    /// <summary>Checks a single host.</summary>
    /// <param name="text">The host name or address.</param>
    /// <returns>The host.</returns>
    /// <exception cref="FormatException">The text is not a host.</exception>
    private static string ParseHost(string text) => Uri.CheckHostName(text) != UriHostNameType.Unknown
        ? text
        : throw new FormatException($"'{text}' is not a host name or an IP address. Enter ports in the other field.");
}
