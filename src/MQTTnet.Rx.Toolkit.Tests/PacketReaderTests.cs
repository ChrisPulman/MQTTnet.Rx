// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Packets;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies that observed packets become entries of the packet monitor.</summary>
public sealed class PacketReaderTests
{
    /// <summary>The topic of the messages.</summary>
    private const string Topic = "plant/value";

    /// <summary>The packet identifier.</summary>
    private const ushort Identifier = 12;

    /// <summary>The authentication method.</summary>
    private const string Method = "SCRAM";

    /// <summary>The client identifier chosen by the broker.</summary>
    private const string AssignedId = "assigned";

    /// <summary>A secret that must not reach an entry.</summary>
    private const string Secret = "hunter2";

    /// <summary>The time of the observations.</summary>
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    /// <summary>Checks that credentials of the client do not reach an entry, and that the client identifier is kept for later packets.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ClientCredentialsAreRemovedAsync()
    {
        var reader = new ClientPacketReader(new());
        var connect = reader.Read(Sent(new MqttConnectPacket { ClientId = "client", Username = Secret, Password = "hunter2"u8.ToArray() }));
        await Assert.That(connect.Raw.IsEmpty).IsTrue();
        await Assert.That(connect.ClientId).IsEqualTo("client");
        await Assert.That(connect.Name).IsEqualTo("CONNECT");
        await Assert.That(string.Join(' ', PacketDetails.GetFields(connect))).DoesNotContain(Secret);
        var connAck = reader.Read(Received(new MqttConnAckPacket { AssignedClientIdentifier = AssignedId }));
        await Assert.That(connAck.ClientId).IsEqualTo(AssignedId);
        var ping = reader.Read(Sent(new MqttPingReqPacket()));
        await Assert.That(ping.ClientId).IsEqualTo(AssignedId);
        await Assert.That(ping.Raw.IsEmpty).IsFalse();
        await Assert.That(ping.Source).IsEqualTo("Client");
        await Assert.That(ping.DirectionText).IsEqualTo("Sent");
        await Assert.That(ping.Sequence).IsGreaterThan(connAck.Sequence);
        await Assert.That(ping.PacketIdentifier).IsNull();
        var anonymous = reader.Read(Sent(new MqttConnectPacket { CleanSession = true }));
        await Assert.That(anonymous.ClientId).IsEmpty();
    }

    /// <summary>Checks that topic aliases are resolved separately for each direction.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ClientTopicAliasesAreResolvedAsync()
    {
        const ushort alias = 3;
        var reader = new ClientPacketReader(new());
        _ = reader.Read(Sent(new MqttPublishPacket { Topic = Topic, TopicAlias = alias }));
        var sent = reader.Read(Sent(new MqttPublishPacket { TopicAlias = alias }));
        await Assert.That(sent.Topic).IsEqualTo(Topic);
        var received = reader.Read(Received(new MqttPublishPacket { TopicAlias = alias }));
        await Assert.That(received.Topic).IsEqualTo("(topic alias 3)");
        await Assert.That(received.DirectionText).IsEqualTo("Received");
    }

    /// <summary>Checks that packets that cannot be decoded are listed as failures.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UndecodablePacketIsFailureAsync()
    {
        var reader = new ClientPacketReader(new());
        var entry = reader.Read(new(Now, MqttPacketFlowDirection.Inbound, MqttProtocolVersion.V500, [0x30, 0x03, 0x00, 0x09, 0x61]));
        await Assert.That(entry.IsFailure).IsTrue();
        await Assert.That(entry.ReasonText).IsEqualTo("Cannot be decoded");
        await Assert.That(entry.DecodeError).IsNotNull();
        await Assert.That(Names(PacketDetails.GetFields(entry))).Contains("Decoding error").And.DoesNotContain("Content");
    }

    /// <summary>Checks that large messages keep only their first bytes.</summary>
    /// <param name="isClient">Whether the client observes the message instead of the broker.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task LargePayloadIsShortenedAsync(bool isClient)
    {
        const int size = PacketEntry.MaximumBytes * 2;
        var publish = PacketFactory.CreatePublish(Topic, MqttQualityOfServiceLevel.AtLeastOnce, Identifier);
        publish.Payload = new(new byte[size]);
        publish.CorrelationData = [1];
        var entry = Read(isClient, publish);
        await Assert.That(entry.Length!.Value).IsGreaterThan(size);
        await Assert.That(entry.PayloadLength).IsEqualTo(size);
        await Assert.That(entry.PacketIdentifier).IsEqualTo(Identifier);
        await Assert.That(entry.Raw.Length).IsLessThanOrEqualTo(PacketEntry.MaximumBytes);
        var kept = (MqttPublishPacket)entry.Packet!;
        await Assert.That(kept.Payload.Length).IsEqualTo(PacketEntry.MaximumBytes);
        await Assert.That(kept.CorrelationData).IsNotNull();
        await Assert.That(publish.Payload.Length).IsEqualTo(size);
    }

    /// <summary>Checks that packets with very large properties keep only the columns of the table.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LargePropertiesAreDroppedAsync()
    {
        var publish = PacketFactory.CreatePublish(Topic, MqttQualityOfServiceLevel.AtLeastOnce, Identifier);
        publish.UserProperties = [new("note", Encoding.UTF8.GetBytes(new string('x', PacketEntry.MaximumBytes)))];
        var entry = Read(false, publish);
        await Assert.That(entry.Packet).IsNull();
        await Assert.That(entry.Topic).IsEqualTo(Topic);
        await Assert.That(entry.DuplicateText).IsEmpty();
        await Assert.That(PacketDetails.GetPayloadText(entry)).IsEmpty();
        await Assert.That(Names(PacketDetails.GetFields(entry))).Contains("Content");
    }

    /// <summary>Checks the names and sizes of the broker packets.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BrokerPacketsHaveNamesAndSizesAsync()
    {
        const int connectSize = 13;
        const int acknowledgementSize = 4;
        var reader = new BrokerPacketReader(new());
        foreach (var (packet, name) in CreateBrokerPackets())
        {
            var entry = reader.Read(Observe(packet, MqttProtocolVersion.V500));
            await Assert.That(entry.Name).IsEqualTo(name);
            await Assert.That(entry.PacketType.ToString()).IsEqualTo(name, StringComparison.OrdinalIgnoreCase);
            await Assert.That(entry.Length!.Value).IsGreaterThan(1).Because(name);
            await Assert.That(entry.Source).IsEqualTo("Broker");
            await Assert.That(entry.ClientId).IsEqualTo(PacketFactory.ClientId);
            await Assert.That(entry.Packet).IsNotNull();
        }

        await Assert.That(reader.Read(Observe(new MqttConnectPacket { ClientId = "a" }, MqttProtocolVersion.V500)).Length!.Value).IsGreaterThan(connectSize);
        await Assert.That(reader.Read(Observe(new MqttPubAckPacket { PacketIdentifier = 1 }, MqttProtocolVersion.V311)).Length).IsEqualTo(acknowledgementSize);
    }

    /// <summary>Checks that credentials of broker clients do not reach an entry, and that the shared packet is not changed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BrokerCredentialsAreRemovedAsync()
    {
        var auth = new MqttAuthPacket { AuthenticationMethod = Method, AuthenticationData = "hunter2"u8.ToArray() };
        var entry = new BrokerPacketReader(new()).Read(Observe(auth, MqttProtocolVersion.V500));
        await Assert.That(entry.Packet).IsNotSameReferenceAs(auth);
        await Assert.That(string.Join(' ', PacketDetails.GetFields(entry))).Contains(Method).And.DoesNotContain(Secret);
        await Assert.That(auth.AuthenticationData).IsNotNull();
    }

    /// <summary>Checks that a packet that MQTTnet cannot encode is listed without a size.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task InvalidBrokerPacketHasNoSizeAsync()
    {
        var reader = new BrokerPacketReader(new());
        var entry = reader.Read(Observe(new MqttAuthPacket(), MqttProtocolVersion.V311));
        await Assert.That(entry.Length).IsNull();
        await Assert.That(entry.Packet).IsNull();
        await Assert.That(reader.Read(Observe(new MqttPingReqPacket(), MqttProtocolVersion.V311)).Length).IsNotNull();
    }

    /// <summary>Creates one packet of each type.</summary>
    /// <returns>The packets with their names.</returns>
    private static IEnumerable<(MqttPacket Packet, string Name)> CreateBrokerPackets()
    {
        var subscribe = new MqttSubscribePacket { PacketIdentifier = Identifier, TopicFilters = [new() { Topic = Topic }] };
        var unsubscribe = new MqttUnsubscribePacket { PacketIdentifier = Identifier, TopicFilters = [Topic] };
        return
        [
            (new MqttConnectPacket { ClientId = PacketFactory.ClientId }, "CONNECT"),
            (new MqttConnAckPacket(), "CONNACK"),
            (PacketFactory.CreatePublish(Topic, MqttQualityOfServiceLevel.ExactlyOnce, Identifier), "PUBLISH"),
            (new MqttPubAckPacket { PacketIdentifier = Identifier }, "PUBACK"),
            (new MqttPubRecPacket { PacketIdentifier = Identifier }, "PUBREC"),
            (new MqttPubRelPacket { PacketIdentifier = Identifier }, "PUBREL"),
            (new MqttPubCompPacket { PacketIdentifier = Identifier }, "PUBCOMP"),
            (subscribe, "SUBSCRIBE"),
            (new MqttSubAckPacket { PacketIdentifier = Identifier, ReasonCodes = [MqttSubscribeReasonCode.GrantedQoS0] }, "SUBACK"),
            (unsubscribe, "UNSUBSCRIBE"),
            (new MqttUnsubAckPacket { PacketIdentifier = Identifier, ReasonCodes = [MqttUnsubscribeReasonCode.Success] }, "UNSUBACK"),
            (new MqttPingReqPacket(), "PINGREQ"),
            (new MqttPingRespPacket(), "PINGRESP"),
            (new MqttDisconnectPacket(), "DISCONNECT"),
            (new MqttAuthPacket { AuthenticationMethod = Method }, "AUTH"),
        ];
    }

    /// <summary>Gets the names of the detail rows.</summary>
    /// <param name="fields">The rows.</param>
    /// <returns>The names.</returns>
    private static List<string> Names(IReadOnlyList<PacketField> fields)
    {
        List<string> names = [];
        foreach (var field in fields)
        {
            names.Add(field.Name);
        }

        return names;
    }

    /// <summary>Creates a packet received by the broker.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="version">The protocol version.</param>
    /// <returns>The observed packet.</returns>
    private static BrokerPacket Observe(MqttPacket packet, MqttProtocolVersion version) =>
        new(Now, MqttPacketFlowDirection.Inbound, PacketFactory.ClientId, packet) { ProtocolVersion = version };

    /// <summary>Reads a message with the reader of a connection end.</summary>
    /// <param name="isClient">Whether the client reads the message instead of the broker.</param>
    /// <param name="publish">The message.</param>
    /// <returns>The entry.</returns>
    private static PacketEntry Read(bool isClient, MqttPublishPacket publish) => isClient
        ? new ClientPacketReader(new()).Read(Sent(publish))
        : new BrokerPacketReader(new()).Read(Observe(publish, MqttProtocolVersion.V500));

    /// <summary>Creates a packet received by the client.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The observed packet.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ClientPacket Received(MqttPacket packet) => PacketFactory.Encode(Now, MqttPacketFlowDirection.Inbound, MqttProtocolVersion.V500, packet);

    /// <summary>Creates a packet sent by the client.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The observed packet.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ClientPacket Sent(MqttPacket packet) => PacketFactory.Encode(Now, MqttPacketFlowDirection.Outbound, MqttProtocolVersion.V500, packet);
}
