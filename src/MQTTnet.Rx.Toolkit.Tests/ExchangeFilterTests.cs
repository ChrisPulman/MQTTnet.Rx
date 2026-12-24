// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Exchanges;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the filter of the exchange table.</summary>
public sealed class ExchangeFilterTests
{
    /// <summary>The topic of the message.</summary>
    private const string Topic = "plant/value";

    /// <summary>Checks which selections list which problems.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SelectionsFollowFindingsAsync()
    {
        await AssertSelectionsAsync(CreateRow(static _ => { }), ExchangeSelection.All, ExchangeSelection.Findings, ExchangeSelection.Open);
        await AssertSelectionsAsync(CreateRow(static exchange => exchange.End(ExchangeState.Completed, DateTimeOffset.UnixEpoch)), ExchangeSelection.All);
        await AssertFindingAsync(ExchangeFindings.Slow, ExchangeSelection.Slow);
        await AssertFindingAsync(ExchangeFindings.Duplicate, ExchangeSelection.Duplicate);
        await AssertFindingAsync(ExchangeFindings.Refused, ExchangeSelection.Refused);
        await AssertFindingAsync(ExchangeFindings.Downgraded, ExchangeSelection.Refused);
        await AssertFindingAsync(ExchangeFindings.Incomplete, ExchangeSelection.Incomplete);
    }

    /// <summary>Checks that the text is found in every searched value.</summary>
    /// <param name="text">The text.</param>
    /// <param name="isMatch">Whether the exchange matches.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(" ", true)]
    [Arguments("PLANT", true)]
    [Arguments("sensor", true)]
    [Arguments("message", true)]
    [Arguments("waiting", true)]
    [Arguments("not sent", true)]
    [Arguments("subscribe", false)]
    public async Task TextIsSearchedAsync(string text, bool isMatch) =>
        await Assert.That((ExchangeFilter.Default with { Text = text }).Matches(CreateRow(static _ => { }))).IsEqualTo(isMatch);

    /// <summary>Checks the selection by observer.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ObserverIsSelectedAsync()
    {
        var row = CreateRow(static _ => { });
        await Assert.That((ExchangeFilter.Default with { Origin = MessageOrigin.Broker }).Matches(row)).IsTrue();
        await Assert.That((ExchangeFilter.Default with { Origin = MessageOrigin.Client }).Matches(row)).IsFalse();
    }

    /// <summary>Checks the selections for one problem of an ended exchange.</summary>
    /// <param name="finding">The problem.</param>
    /// <param name="selection">The special selection.</param>
    /// <returns>The asynchronous assertions.</returns>
    private static Task AssertFindingAsync(ExchangeFindings finding, ExchangeSelection selection)
    {
        var row = CreateRow(exchange =>
        {
            _ = exchange.AddFinding(finding, "note");
            exchange.End(ExchangeState.Completed, DateTimeOffset.UnixEpoch);
        });
        return AssertSelectionsAsync(row, ExchangeSelection.All, ExchangeSelection.Findings, selection);
    }

    /// <summary>Checks that exactly the expected selections list an exchange.</summary>
    /// <param name="row">The exchange.</param>
    /// <param name="expected">The selections.</param>
    /// <returns>The asynchronous assertions.</returns>
    private static async Task AssertSelectionsAsync(ExchangeRow row, params ExchangeSelection[] expected)
    {
        foreach (var selection in Enum.GetValues<ExchangeSelection>())
        {
            await Assert.That((ExchangeFilter.Default with { Selection = selection }).Matches(row)).IsEqualTo(Array.IndexOf(expected, selection) >= 0);
        }
    }

    /// <summary>Creates the row of an open message exchange.</summary>
    /// <param name="change">Changes the exchange.</param>
    /// <returns>The row.</returns>
    private static ExchangeRow CreateRow(Action<PacketExchange> change)
    {
        var publish = PacketFactory.CreatePublish(Topic, MqttQualityOfServiceLevel.AtLeastOnce, 1);
        var packet = new Packets.BrokerPacketReader(new()).Read(new(
            DateTimeOffset.UnixEpoch,
            MqttPacketFlowDirection.Inbound,
            PacketFactory.ClientId,
            publish));
        var exchange = new PacketExchange(1, ExchangeKind.MessageQoS1, packet.Direction, packet);
        exchange.AddStep(packet, "PUBACK");
        change(exchange);
        return new(exchange, DateTimeOffset.UnixEpoch);
    }
}
