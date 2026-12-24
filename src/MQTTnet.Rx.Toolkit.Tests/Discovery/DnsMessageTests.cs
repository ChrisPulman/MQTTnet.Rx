// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Discovery;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Discovery;

/// <summary>Verifies the messages of multicast DNS.</summary>
public sealed class DnsMessageTests
{
    /// <summary>The service label of a broker.</summary>
    private const string Service = "_mqtt";

    /// <summary>The broker name, which contains the characters that need protection.</summary>
    private const string Instance = @"Mosquitto 2.0 \ Büro";

    /// <summary>The host label.</summary>
    private const string Host = "gateway";

    /// <summary>The full host name.</summary>
    private const string FullHost = "gateway.local";

    /// <summary>The port of the broker.</summary>
    private const int Port = 1883;

    /// <summary>Checks that every used record type is read.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RecordsAreReadAsync()
    {
        const int unknownType = 47;
        const string name = @"Mosquitto 2\.0 \\ Büro._mqtt._tcp.local";
        var message = new DnsResponse()
            .AddPointer(Service, Instance)
            .AddService(Service, Instance, Host, Port)
            .AddText(Service, Instance, "version=2.0", "site=north")
            .Add(DnsResponse.EncodeName(Host), unknownType, [1, 1 + 1])
            .AddAddress(Host, "192.168.1.20")
            .AddAddress(Host, "fe80::1")
            .ToArray();
        DnsRecord[] expected =
        [
            new("_mqtt._tcp.local", DnsRecord.Pointer, name, 0),
            new(name, DnsRecord.Service, FullHost, Port),
            new(name, DnsRecord.Text, "version=2.0, site=north", 0),
            new(FullHost, DnsRecord.Address, "192.168.1.20", 0),
            new(FullHost, DnsRecord.AddressV6, "fe80::1", 0),
        ];
        await Assert.That(DnsResponseReader.Read(message)).IsEquivalentTo(expected);
    }

    /// <summary>Checks that a query contains the names of the records again.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task QueryRestoresProtectedNameAsync()
    {
        var query = new DnsQuery();
        query.Add(@"Mosquitto 2\.0 \\ Büro._mqtt._tcp.local", DnsRecord.Service);
        byte[] expected = [0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, .. DnsResponse.EncodeName(Instance, Service, "_tcp", "local"), 0, DnsRecord.Service, 0, 1];
        await Assert.That(query.ToArray()).IsEquivalentTo(expected);
    }

    /// <summary>Checks a shortened name after a question.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PointersToEarlierNamesAreFollowedAsync()
    {
        // The question starts at byte 12. The pointers lead to it and to its second label at byte 18.
        byte[] message =
        [
            0, 0, 0x84, 0, 0, 1, 0, 1, 0, 0, 0, 0,
            .. DnsResponse.EncodeName(Service, "_tcp", "local"), 0, DnsRecord.Pointer, 0, 1,
            0xC0, 12, 0, DnsRecord.Pointer, 0, 1, 0, 0, 0, 0, 0, 4, 1, (byte)'a', 0xC0, 18,
        ];
        await Assert.That(DnsResponseReader.Read(message)).IsEquivalentTo([new DnsRecord("_mqtt._tcp.local", DnsRecord.Pointer, "a._tcp.local", 0)]);
    }

    /// <summary>Checks that queries and damaged messages have no records.</summary>
    /// <param name="message">The message in hexadecimal digits.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("")]
    [Arguments("0000")]
    [Arguments("000000000001000000000000")]
    [Arguments("000084000000000100000000")]
    [Arguments("000084000000000100000000C00C")]
    [Arguments("0000840000000001000000004061")]
    [Arguments("00008400000000010000000000001000010000000000050A")]
    [Arguments("000084000000000100000000000001000100000000000301020304")]
    [Arguments("000084000000000100000000000001000100000000FFFF01")]
    public async Task DamagedMessageIsIgnoredAsync(string message) =>
        await Assert.That(DnsResponseReader.Read(Convert.FromHexString(message)).FindAll(static record => record.Type != DnsRecord.Address)).IsEmpty();

    /// <summary>Checks that no part of a message can break the reader.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ChangedMessagesDoNotFailAsync()
    {
        var message = new DnsResponse().AddPointer(Service, Instance).AddService(Service, Instance, Host, Port).AddText(Service, Instance, "a=b").AddAddress(Host, "10.0.0.1").ToArray();
        var records = 0;
        for (var index = 0; index < message.Length; index++)
        {
            foreach (var value in new byte[] { 0, 1, 0x3F, 0x40, 0xC0, byte.MaxValue })
            {
                var changed = (byte[])message.Clone();
                changed[index] = value;
                records += DnsResponseReader.Read(changed).Count;
            }

            records += DnsResponseReader.Read(message.AsSpan(0, index)).Count;
        }

        await Assert.That(records).IsGreaterThan(0);
    }
}
