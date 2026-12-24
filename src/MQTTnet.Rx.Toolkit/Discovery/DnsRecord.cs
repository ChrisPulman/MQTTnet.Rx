// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Describes a DNS record used for service discovery.</summary>
/// <param name="Name">The record name.</param>
/// <param name="Type">The record type.</param>
/// <param name="Value">The name in a PTR or SRV record, the properties of a TXT record, or the address of an A or AAAA record.</param>
/// <param name="Port">The port of an SRV record, or 0.</param>
internal sealed record DnsRecord(string Name, int Type, string Value, int Port)
{
    /// <summary>The type of a record with an IPv4 address.</summary>
    internal const int Address = 1;

    /// <summary>The type of a record with an IPv6 address.</summary>
    internal const int AddressV6 = 28;

    /// <summary>The type of a record that points to another name.</summary>
    internal const int Pointer = 12;

    /// <summary>The type of a record with the host and the port of a service.</summary>
    internal const int Service = 33;

    /// <summary>The type of a record with properties.</summary>
    internal const int Text = 16;
}
