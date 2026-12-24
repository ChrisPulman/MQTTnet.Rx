// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Text;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Hosting;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the texts of the broker monitor.</summary>
public sealed class BrokerFormatTests
{
    /// <summary>Checks the text of session expiry intervals.</summary>
    /// <param name="seconds">The interval.</param>
    /// <param name="expected">The expected text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(0U, "Not set")]
    [Arguments(uint.MaxValue, "Never")]
    [Arguments(90_061U, "After 1.01:01:01")]
    public async Task ExpiryIsReadableAsync(uint seconds, string expected) => await Assert.That(BrokerFormat.DescribeExpiry(seconds)).IsEqualTo(expected);

    /// <summary>Checks the names of the MQTT versions.</summary>
    /// <param name="version">The version.</param>
    /// <param name="expected">The expected text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(MqttProtocolVersion.V500, "5.0")]
    [Arguments(MqttProtocolVersion.V311, "3.1.1")]
    [Arguments(MqttProtocolVersion.V310, "3.1")]
    public async Task ProtocolIsNamedAsync(MqttProtocolVersion version, string expected) => await Assert.That(BrokerFormat.DescribeProtocol(version)).IsEqualTo(expected);

    /// <summary>Checks that the changing port of a client is omitted.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task HostOmitsPortAsync()
    {
        await Assert.That(BrokerFormat.DescribeHost(new IPEndPoint(IPAddress.Loopback, 1))).IsEqualTo("127.0.0.1");
        await Assert.That(BrokerFormat.DescribeHost(new UnixDomainSocketEndPoint("broker.sock"))).IsEqualTo("broker.sock");
        await Assert.That(BrokerFormat.DescribeHost(null)).IsEmpty();
    }

    /// <summary>Checks that only changed subscription options are listed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OptionsListChangesAsync()
    {
        await Assert.That(BrokerFormat.DescribeOptions(new())).IsEmpty();
        var filter = new MqttTopicFilterBuilder().WithNoLocal().WithRetainAsPublished().WithRetainHandling(MqttRetainHandling.SendAtSubscribeIfNewSubscriptionOnly);
        await Assert.That(BrokerFormat.DescribeOptions(filter.WithTopic("a").Build())).IsEqualTo("no local, retain as published, retained messages only when new");
        await Assert.That(BrokerFormat.DescribeOptions(new() { RetainHandling = MqttRetainHandling.DoNotSendOnSubscribe })).IsEqualTo("no retained messages");
    }

    /// <summary>Checks the load with and without an earlier value.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LoadContainsRatesAsync()
    {
        const int seconds = 2;
        const long received = 10;
        const long receivedLater = 15;
        const long sent = 20;
        const long sentLater = 60;
        const long bytes = 100;
        const long kilobyte = 1_024;
        var idle = BrokerSnapshot.Empty.Statistics;
        var previous = idle with
        {
            Traffic = new(kilobyte, bytes, 0, 0, received, sent),
        };
        var current = previous with
        {
            CapturedAt = idle.CapturedAt.AddSeconds(seconds),
            ConnectedClients = 1,
            Traffic = previous.Traffic with { MessagesReceived = receivedLater, MessagesSent = sentLater },
        };
        var first = $"Clients: 1, sessions: 0, subscriptions: 0, retained messages: 0{Environment.NewLine}";
        await Assert.That(BrokerFormat.DescribeLoad(current, null))
            .IsEqualTo($"{first}Messages received: {receivedLater}, {0:N1}/s ({1:N1} KB), sent: {sentLater}, {0:N1}/s ({bytes} B)");
        const double receivedRate = (double)(receivedLater - received) / seconds;
        const double sentRate = (double)(sentLater - sent) / seconds;
        await Assert.That(BrokerFormat.DescribeLoad(current, previous))
            .IsEqualTo($"{first}Messages received: {receivedLater}, {receivedRate:N1}/s ({1:N1} KB), sent: {sentLater}, {sentRate:N1}/s ({bytes} B)");
    }

    /// <summary>Checks the summary of the problems.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ProblemsAreSummarizedAsync()
    {
        const int replaced = 2;
        const int dropped = 3;
        const int unread = 4;
        const string summary = "Since the start: 1 denied connections, 2 replaced clients, 3 dropped messages, 4 messages without a subscriber.";
        var totals = new BrokerIncidentTotals(1, replaced, dropped, unread);
        await Assert.That(BrokerFormat.DescribeProblems(totals, 0)).IsEqualTo(summary);
        await Assert.That(BrokerFormat.DescribeProblems(totals, 1)).IsEqualTo($"{summary} The list is full, so 1 of them are only counted.");
    }

    /// <summary>Checks the unit of a size.</summary>
    /// <param name="bytes">The size.</param>
    /// <param name="number">The expected number.</param>
    /// <param name="unit">The expected unit.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(1_536D, 1.5, "KB")]
    [Arguments(-1_572_864D, -1.5, "MB")]
    [Arguments(1_125_899_906_842_624D, 1_024D, "TB")]
    public async Task SizeHasSuitableUnitAsync(double bytes, double number, string unit) => await Assert.That(ByteSize.Format(bytes)).IsEqualTo($"{number:N1} {unit}");

    /// <summary>Checks that small sizes have no fraction.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SmallSizeHasNoFractionAsync()
    {
        const int bytes = 1_023;
        await Assert.That(ByteSize.Format(bytes)).IsEqualTo($"{bytes:N0} B");
    }

    /// <summary>Checks that a long payload is cut between two characters.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PreviewCutsBetweenCharactersAsync()
    {
        const string threeBytes = "\u20ac";
        var full = new string('x', PayloadPreview.MaximumBytes);
        await Assert.That(CreatePreview(full)).IsEqualTo(full);
        await Assert.That(CreatePreview($"{full}y")).IsEqualTo($"{full}…");
        await Assert.That(CreatePreview($"{full[1..]}{threeBytes}")).IsEqualTo($"{full[1..]}…");
        var continuations = new byte[PayloadPreview.MaximumBytes + 1];
        Array.Fill(continuations, (byte)0x80);
        await Assert.That(PayloadPreview.Create(new(continuations))).EndsWith("80…");

        static string CreatePreview(string text) => PayloadPreview.Create(new(Encoding.UTF8.GetBytes(text)));
    }
}
