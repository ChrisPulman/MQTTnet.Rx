// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Packets;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the filter of the packet monitor.</summary>
public sealed class PacketFilterTests
{
    /// <summary>The packet identifier.</summary>
    private const ushort Identifier = 12;

    /// <summary>Checks that the text is found in every searched value.</summary>
    /// <param name="text">The text.</param>
    /// <param name="isMatch">Whether the refused message matches.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("", true)]
    [Arguments("  ", true)]
    [Arguments(" SENSOR ", true)]
    [Arguments("puback", true)]
    [Arguments("authorized", true)]
    [Arguments("12", true)]
    [Arguments("13", false)]
    [Arguments("plant", false)]
    public async Task TextIsSearchedAsync(string text, bool isMatch)
    {
        var entry = Read(new MqttPubAckPacket { PacketIdentifier = Identifier, ReasonCode = MqttPubAckReasonCode.NotAuthorized });
        await Assert.That((PacketFilter.All with { Text = text }).Matches(entry)).IsEqualTo(isMatch);
    }

    /// <summary>Checks that the topic is searched.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TopicIsSearchedAsync()
    {
        var entry = Read(PacketFactory.CreatePublish("plant/value", MqttQualityOfServiceLevel.AtMostOnce, 0));
        await Assert.That((PacketFilter.All with { Text = "VALUE" }).Matches(entry)).IsTrue();
    }

    /// <summary>Checks that each packet type belongs to one group.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task GroupsSelectPacketTypesAsync()
    {
        (MqttPacket Packet, PacketGroup Group)[] cases =
        [
            (new MqttConnectPacket(), PacketGroup.Connection),
            (new MqttDisconnectPacket(), PacketGroup.Connection),
            (PacketFactory.CreatePublish("a", MqttQualityOfServiceLevel.AtMostOnce, 0), PacketGroup.Messages),
            (new MqttPubAckPacket { PacketIdentifier = 1 }, PacketGroup.Acknowledgements),
            (new MqttPubCompPacket { PacketIdentifier = 1 }, PacketGroup.Acknowledgements),
            (new MqttSubscribePacket { PacketIdentifier = 1, TopicFilters = [new() { Topic = "a" }] }, PacketGroup.Subscriptions),
            (new MqttUnsubAckPacket { PacketIdentifier = 1, ReasonCodes = [MqttUnsubscribeReasonCode.Success] }, PacketGroup.Subscriptions),
            (new MqttPingReqPacket(), PacketGroup.KeepAlive),
            (new MqttPingRespPacket(), PacketGroup.KeepAlive),
        ];
        foreach (var (packet, expected) in cases)
        {
            var entry = Read(packet);
            foreach (var group in Enum.GetValues<PacketGroup>())
            {
                await Assert.That((PacketFilter.All with { Group = group }).Matches(entry)).IsEqualTo(group == PacketGroup.All || group == expected);
            }
        }
    }

    /// <summary>Checks the selection by observer and by failure.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ObserverAndFailureAreSelectedAsync()
    {
        var accepted = Read(new MqttPubAckPacket { PacketIdentifier = 1 });
        var refused = Read(new MqttPubAckPacket { PacketIdentifier = 1, ReasonCode = MqttPubAckReasonCode.QuotaExceeded });
        await Assert.That((PacketFilter.All with { Origin = MessageOrigin.Client }).Matches(accepted)).IsFalse();
        await Assert.That((PacketFilter.All with { Origin = MessageOrigin.Broker }).Matches(accepted)).IsTrue();
        await Assert.That((PacketFilter.All with { IsFailureRequired = true }).Matches(accepted)).IsFalse();
        await Assert.That((PacketFilter.All with { IsFailureRequired = true }).Matches(refused)).IsTrue();
    }

    /// <summary>Reads a packet received by the broker.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The entry.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static PacketEntry Read(MqttPacket packet) =>
        new BrokerPacketReader(new()).Read(new(DateTimeOffset.UnixEpoch, MqttPacketFlowDirection.Inbound, PacketFactory.ClientId, packet));
}
