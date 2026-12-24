// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Packets;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the explanation of reason codes.</summary>
public sealed class PacketReasonsTests
{
    /// <summary>Checks that every reason code defined by MQTT has an explanation in words.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EveryReasonCodeIsExplainedAsync()
    {
        foreach (var packet in CreatePackets())
        {
            var reason = PacketReasons.Read(packet)!;
            await Assert.That(reason.Explanation).StartsWith($"{reason.Name} (0x");
            await Assert.That(reason.Explanation).DoesNotContain("does not define").Because(reason.Explanation);
        }
    }

    /// <summary>Checks which codes are failures.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task HighCodesAreFailuresAsync()
    {
        var accepted = PacketReasons.Read(new MqttPubAckPacket { ReasonCode = MqttPubAckReasonCode.NoMatchingSubscribers })!;
        await Assert.That(accepted.IsFailure).IsFalse();
        var refused = PacketReasons.Read(new MqttPubAckPacket { ReasonCode = MqttPubAckReasonCode.NotAuthorized, ReasonString = "read only" })!;
        await Assert.That(refused.IsFailure).IsTrue();
        await Assert.That(refused.Name).IsEqualTo("NotAuthorized");
        await Assert.That(refused.Explanation).EndsWith(". The sender says: \"read only\"");
        await Assert.That(PacketReasons.Read(new MqttPingReqPacket())).IsNull();
        await Assert.That(PacketReasons.Read(new MqttSubAckPacket())).IsNull();
        await Assert.That(PacketReasons.Read(new MqttUnsubAckPacket())).IsNull();
        var unknown = PacketReasons.Read(new MqttPubAckPacket { ReasonCode = (MqttPubAckReasonCode)0xFE })!;
        await Assert.That(unknown.Explanation).IsEqualTo("254 (0xFE): MQTT does not define this code");
    }

    /// <summary>Checks the return codes of MQTT 3, which have other numbers.</summary>
    /// <param name="code">The return code.</param>
    /// <param name="name">The expected name.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(MqttConnectReturnCode.ConnectionRefusedUnacceptableProtocolVersion, "UnsupportedProtocolVersion")]
    [Arguments(MqttConnectReturnCode.ConnectionRefusedBadUsernameOrPassword, "BadUserNameOrPassword")]
    [Arguments(MqttConnectReturnCode.ConnectionRefusedNotAuthorized, "NotAuthorized")]
    [Arguments((MqttConnectReturnCode)9, "9")]
    public async Task ReturnCodesAreFailuresAsync(MqttConnectReturnCode code, string name)
    {
        var reason = PacketReasons.Read(new MqttConnAckPacket { ReturnCode = code })!;
        await Assert.That(reason.IsFailure).IsTrue();
        await Assert.That(reason.Name).IsEqualTo(name);
        await Assert.That(reason.Explanation).StartsWith($"{name} (0x0{(int)code}): ");
    }

    /// <summary>Checks that the codes of several topic filters are listed once each.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SeveralCodesAreCombinedAsync()
    {
        List<MqttSubscribeReasonCode> codes = [MqttSubscribeReasonCode.GrantedQoS0, MqttSubscribeReasonCode.GrantedQoS0, MqttSubscribeReasonCode.NotAuthorized];
        var reason = PacketReasons.Read(new MqttSubAckPacket { ReasonCodes = codes })!;
        await Assert.That(reason.Name).IsEqualTo("GrantedQoS0, NotAuthorized");
        await Assert.That(reason.IsFailure).IsTrue();
        await Assert.That(reason.Explanation).Contains("at most once; NotAuthorized (0x87)");
        var all = PacketReasons.Read(new MqttSubAckPacket { ReasonCodes = [.. Enum.GetValues<MqttSubscribeReasonCode>()] })!;
        await Assert.That(all.IsFailure).IsTrue();
        await Assert.That(all.Name.Split(", ").Length).IsLessThan(Enum.GetValues<MqttSubscribeReasonCode>().Length);
    }

    /// <summary>Creates packets with every defined reason code.</summary>
    /// <returns>The packets.</returns>
    private static List<MqttPacket> CreatePackets() =>
    [
        .. Create<MqttConnectReasonCode>(static code => new MqttConnAckPacket { ReasonCode = code }),
        .. Create<MqttPubAckReasonCode>(static code => new MqttPubAckPacket { ReasonCode = code }),
        .. Create<MqttPubRecReasonCode>(static code => new MqttPubRecPacket { ReasonCode = code }),
        .. Create<MqttPubRelReasonCode>(static code => new MqttPubRelPacket { ReasonCode = code }),
        .. Create<MqttPubCompReasonCode>(static code => new MqttPubCompPacket { ReasonCode = code }),
        .. Create<MqttSubscribeReasonCode>(static code => new MqttSubAckPacket { ReasonCodes = [code] }),
        .. Create<MqttUnsubscribeReasonCode>(static code => new MqttUnsubAckPacket { ReasonCodes = [code] }),
        .. Create<MqttDisconnectReasonCode>(static code => new MqttDisconnectPacket { ReasonCode = code }),
        .. Create<MqttAuthenticateReasonCode>(static code => new MqttAuthPacket { ReasonCode = code }),
    ];

    /// <summary>Creates one packet for each value of a reason code type.</summary>
    /// <typeparam name="T">The reason code type.</typeparam>
    /// <param name="create">Creates a packet.</param>
    /// <returns>The packets.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttPacket[] Create<T>(Converter<T, MqttPacket> create)
        where T : struct, Enum => Array.ConvertAll(Enum.GetValues<T>(), create);
}
