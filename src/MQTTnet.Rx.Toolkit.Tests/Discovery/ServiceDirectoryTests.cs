// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Discovery;

namespace MQTTnet.Rx.Toolkit.Tests.Discovery;

/// <summary>Verifies how DNS records become brokers.</summary>
public sealed class ServiceDirectoryTests
{
    /// <summary>The number of questions that every query contains.</summary>
    private const int BasicQuestions = 2;

    /// <summary>The position of the number of questions in a query.</summary>
    private const int CountOffset = 4;

    /// <summary>The port of the brokers.</summary>
    private const int Port = 1883;

    /// <summary>The host of the brokers.</summary>
    private const string Host = "gateway.local";

    /// <summary>A name without the service.</summary>
    private const string Name = "broker";

    /// <summary>Checks that missing records are requested until the broker is complete.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingRecordsAreRequestedAsync()
    {
        const string instance = @"Line 1\.2._MQTT._tcp.local";
        var directory = new ServiceDirectory();
        await Assert.That(CountQuestions(directory)).IsEqualTo(BasicQuestions);
        directory.Add([new("_ssh._tcp.local", DnsRecord.Pointer, "other", 0), new("_MQTT._tcp.local", DnsRecord.Pointer, instance, 0)]);
        await Assert.That(CountQuestions(directory)).IsEqualTo(BasicQuestions + BasicQuestions);
        await Assert.That(directory.GetBrokers()).IsEmpty();
        directory.Add([new(instance, DnsRecord.Service, Host, Port)]);
        await Assert.That(CountQuestions(directory)).IsEqualTo(BasicQuestions + 1);
        await Assert.That(directory.GetBrokers()[0]).IsEqualTo(new(Host, Port, ProbeTransport.Tcp, "Line 1.2", "mDNS", "gateway.local."));
        directory.Add([new(Host, DnsRecord.AddressV6, "fe80::1", 0)]);
        await Assert.That(directory.GetBrokers()[0].Host).IsEqualTo("fe80::1");
        directory.Add([new(Host, DnsRecord.Address, "10.0.0.5", 0), new(instance, DnsRecord.Text, "version=2", 0)]);
        await Assert.That(CountQuestions(directory)).IsEqualTo(BasicQuestions);
        await Assert.That(directory.GetBrokers()).IsEquivalentTo([new DiscoveredBroker("10.0.0.5", Port, ProbeTransport.Tcp, "Line 1.2", "mDNS", "gateway.local. version=2")]);
    }

    /// <summary>Checks a broker with TLS whose name does not contain the service.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SecureServiceUsesTlsAsync()
    {
        var directory = new ServiceDirectory();
        directory.Add([new(ServiceDirectory.SecureService, DnsRecord.Pointer, Name, 0), new(Name, DnsRecord.Service, Host, Port)]);
        await Assert.That(directory.GetBrokers()).IsEquivalentTo([new DiscoveredBroker(Host, Port, ProbeTransport.Tls, Name, "mDNS", "gateway.local.")]);
    }

    /// <summary>Checks that a flood of records is limited.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RecordsAndQuestionsAreLimitedAsync()
    {
        var directory = new ServiceDirectory();
        List<DnsRecord> records = [];
        for (var index = 0; index < ServiceDirectory.MaximumRecords + 1; index++)
        {
            var name = index.ToString(CultureInfo.InvariantCulture);
            records.Add(new(ServiceDirectory.PlainService, DnsRecord.Pointer, name, 0));
        }

        directory.Add(records);
        await Assert.That(CountQuestions(directory)).IsEqualTo(ServiceDirectory.MaximumQuestions);
        directory.Add([new("0", DnsRecord.Service, Host, Port)]);
        await Assert.That(directory.GetBrokers()).IsEmpty();
    }

    /// <summary>Counts the questions of the next query.</summary>
    /// <param name="directory">The directory.</param>
    /// <returns>The number of questions.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CountQuestions(ServiceDirectory directory) => BinaryPrimitives.ReadUInt16BigEndian(directory.CreateQuery().AsSpan(CountOffset));
}
