// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Rx.Toolkit.Discovery;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Builds DNS responses. Names contain no protected characters.</summary>
internal sealed class DnsResponse
{
    /// <summary>The flags of an authoritative response.</summary>
    private const ushort Flags = 0x8400;

    /// <summary>The Internet class with the bit that replaces older records.</summary>
    private const ushort RecordClass = 0x8001;

    /// <summary>The last label of every name.</summary>
    private const string Domain = "local";

    /// <summary>The label of the transport protocol.</summary>
    private const string Protocol = "_tcp";

    /// <summary>Stores the records.</summary>
    private readonly List<byte> _records = [];

    /// <summary>Counts the records.</summary>
    private ushort _count;

    /// <summary>Encodes a name.</summary>
    /// <param name="labels">The labels.</param>
    /// <returns>The bytes.</returns>
    internal static byte[] EncodeName(params string[] labels)
    {
        List<byte> name = [];
        foreach (var label in labels)
        {
            var bytes = Encoding.UTF8.GetBytes(label);
            name.Add((byte)bytes.Length);
            name.AddRange(bytes);
        }

        name.Add(0);
        return [.. name];
    }

    /// <summary>Encodes a 16-bit number.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The bytes.</returns>
    internal static byte[] EncodeNumber(int value)
    {
        var bytes = new byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)value);
        return bytes;
    }

    /// <summary>Adds a record.</summary>
    /// <param name="name">The encoded name.</param>
    /// <param name="type">The record type.</param>
    /// <param name="data">The record data.</param>
    /// <returns>This builder.</returns>
    internal DnsResponse Add(byte[] name, int type, byte[] data)
    {
        _records.AddRange(name);
        _records.AddRange(EncodeNumber(type));
        _records.AddRange(EncodeNumber(RecordClass));
        _records.AddRange(new byte[sizeof(uint)]);
        _records.AddRange(EncodeNumber(data.Length));
        _records.AddRange(data);
        _count++;
        return this;
    }

    /// <summary>Adds the address of a host.</summary>
    /// <param name="host">The host label.</param>
    /// <param name="address">The address.</param>
    /// <returns>This builder.</returns>
    internal DnsResponse AddAddress(string host, string address)
    {
        var bytes = IPAddress.Parse(address).GetAddressBytes();
        return Add(EncodeName(host, Domain), bytes.Length == sizeof(uint) ? DnsRecord.Address : DnsRecord.AddressV6, bytes);
    }

    /// <summary>Announces a broker.</summary>
    /// <param name="service">The service label, such as _mqtt.</param>
    /// <param name="instance">The broker name.</param>
    /// <returns>This builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal DnsResponse AddPointer(string service, string instance) =>
        Add(EncodeName(service, Protocol, Domain), DnsRecord.Pointer, EncodeName(instance, service, Protocol, Domain));

    /// <summary>Adds the host and the port of a broker.</summary>
    /// <param name="service">The service label, such as _mqtt.</param>
    /// <param name="instance">The broker name.</param>
    /// <param name="host">The host label.</param>
    /// <param name="port">The port.</param>
    /// <returns>This builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal DnsResponse AddService(string service, string instance, string host, int port) =>
        Add(EncodeName(instance, service, Protocol, Domain), DnsRecord.Service, [0, 0, 0, 0, .. EncodeNumber(port), .. EncodeName(host, Domain)]);

    /// <summary>Adds the properties of a broker.</summary>
    /// <param name="service">The service label, such as _mqtt.</param>
    /// <param name="instance">The broker name.</param>
    /// <param name="properties">The properties.</param>
    /// <returns>This builder.</returns>
    internal DnsResponse AddText(string service, string instance, params string[] properties)
    {
        var data = EncodeName(properties);
        return Add(EncodeName(instance, service, Protocol, Domain), DnsRecord.Text, data);
    }

    /// <summary>Gets the message.</summary>
    /// <returns>The bytes.</returns>
    internal byte[] ToArray() => [.. EncodeNumber(0), .. EncodeNumber(Flags), .. EncodeNumber(0), .. EncodeNumber(_count), .. EncodeNumber(0), .. EncodeNumber(0), .. _records];
}
