// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Packets;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the description of packets.</summary>
public sealed class PacketDetailsTests
{
    /// <summary>The value of counters.</summary>
    private const ushort Count = 20;

    /// <summary>The text of counters.</summary>
    private const string CountText = "20";

    /// <summary>The value of durations.</summary>
    private const ushort Seconds = 30;

    /// <summary>The text of durations.</summary>
    private const string SecondsText = "30 s";

    /// <summary>The value of sizes.</summary>
    private const uint Size = 1000;

    /// <summary>The name of the keep alive row.</summary>
    private const string KeepAlive = "Keep alive";

    /// <summary>The authentication method.</summary>
    private const string Method = "SCRAM";

    /// <summary>The text of a set flag.</summary>
    private const string Yes = "yes";

    /// <summary>The text shown instead of a secret.</summary>
    private const string Mask = "***";

    /// <summary>The name of a user property.</summary>
    private const string SiteName = "site";

    /// <summary>The value of a user property.</summary>
    private const string SiteValue = "north";

    /// <summary>The detail row of the user property.</summary>
    private static readonly PacketField SiteField = new($"User property {SiteName}", SiteValue);

    /// <summary>Checks the details of a message with every property.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MessageShowsEveryPropertyAsync()
    {
        var publish = PacketFactory.CreatePublish("plant/value", MqttQualityOfServiceLevel.ExactlyOnce, 1);
        publish.Payload = new("value\n42 and some more bytes"u8.ToArray());
        publish.Dup = true;
        publish.Retain = true;
        publish.TopicAlias = Count;
        publish.ContentType = "text/plain";
        publish.PayloadFormatIndicator = MqttPayloadFormatIndicator.CharacterData;
        publish.MessageExpiryInterval = Seconds;
        publish.ResponseTopic = "answer";
        publish.CorrelationData = [0xAB];
        publish.SubscriptionIdentifiers = [1, Count];
        publish.UserProperties = [CreateSite(), new("Access-Token", "abc"u8.ToArray())];
        var entry = Read(publish);
        var fields = PacketDetails.GetFields(entry);
        await Assert.That(fields[0].Value).IsEqualTo("PUBLISH, received by the broker");
        await AssertFieldsAsync(
            fields,
            new("Topic", "plant/value"),
            new("Quality of service", "2"),
            new("Duplicate", Yes),
            new("Retain", Yes),
            new("Payload size", "28 bytes"),
            new("Topic alias", CountText),
            new("Content type", "text/plain"),
            new("Payload format", "CharacterData"),
            new("Message expiry", SecondsText),
            new("Response topic", "answer"),
            new("Correlation data", "AB"),
            new("Subscription identifiers", "1, 20"),
            SiteField,
            new("User property Access-Token", Mask));
        await Assert.That(PacketDetails.GetPayloadText(entry)).IsEqualTo("value\n42 and some more bytes");
        await Assert.That(PacketDetails.GetHexView(entry)).IsEqualTo(
            "0000  76 61 6C 75 65 0A 34 32 20 61 6E 64 20 73 6F 6D  value.42 and som\n0010  65 20 6D 6F 72 65 20 62 79 74 65 73              e more bytes\n");
    }

    /// <summary>Checks that properties without a value are left out.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingPropertiesAreLeftOutAsync()
    {
        const int rows = 7;
        var fields = PacketDetails.GetFields(Read(PacketFactory.CreatePublish("a", MqttQualityOfServiceLevel.AtMostOnce, 0)));
        await Assert.That(fields).Contains(new PacketField("Duplicate", "no"));
        await Assert.That(fields).Count().IsEqualTo(rows + 1);
    }

    /// <summary>Checks the details of a connection request with a will message.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ConnectShowsOptionsAsync()
    {
        var connect = new MqttConnectPacket
        {
            ClientId = PacketFactory.ClientId,
            CleanSession = true,
            KeepAlivePeriod = Seconds,
            Username = "operator",
            Password = [1],
            AuthenticationMethod = Method,
            AuthenticationData = [1],
            SessionExpiryInterval = Seconds,
            ReceiveMaximum = Count,
            MaximumPacketSize = Size,
            TopicAliasMaximum = Count,
            WillFlag = true,
            WillTopic = "plant/status",
            WillMessage = "offline"u8.ToArray(),
            WillQoS = MqttQualityOfServiceLevel.AtLeastOnce,
            WillRetain = true,
            WillDelayInterval = Seconds,
            WillMessageExpiryInterval = Seconds,
            WillContentType = "text",
            WillResponseTopic = "plant/answer",
            WillUserProperties = [new("reason", "lost"u8.ToArray())],
            UserProperties = [CreateSite()],
        };
        await AssertFieldsAsync(
            PacketDetails.GetFields(Read(connect)),
            new("Clean start", Yes),
            new(KeepAlive, SecondsText),
            new("User name", Mask),
            new("Password", Mask),
            new("Authentication method", Method),
            new("Authentication data", Mask),
            new("Session expiry", SecondsText),
            new("Receive maximum", CountText),
            new("Maximum packet size", "1,000 bytes"),
            new("Topic alias maximum", CountText),
            SiteField,
            new("Will topic", "plant/status"),
            new("Will quality of service", "1"),
            new("Will retain", Yes),
            new("Will payload", "offline"),
            new("Will delay", SecondsText),
            new("Will expiry", SecondsText),
            new("Will content type", "text"),
            new("Will response topic", "plant/answer"),
            new("Will user property reason", "lost"));
        var plain = PacketDetails.GetFields(Read(new MqttConnectPacket { CleanSession = true }));
        await AssertFieldsAsync(plain, new PacketField(KeepAlive, "switched off"));
        await Assert.That(plain).DoesNotContain(new PacketField("User name", Mask));
    }

    /// <summary>Checks the details of the answer to a connection request.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ConnAckShowsLimitsAsync()
    {
        var connAck = new MqttConnAckPacket
        {
            IsSessionPresent = true,
            AssignedClientIdentifier = "assigned",
            ServerKeepAlive = Seconds,
            SessionExpiryInterval = Seconds,
            ReceiveMaximum = Count,
            MaximumPacketSize = Size,
            TopicAliasMaximum = Count,
            AuthenticationMethod = Method,
            AuthenticationData = [1],
            ResponseInformation = "answers/",
            ServerReference = "other:1883",
            UserProperties = [CreateSite()],
        };
        await AssertFieldsAsync(
            PacketDetails.GetFields(Read(connAck)),
            new("Reason", "Success (0x00): accepted"),
            new("Session present", Yes),
            new("Assigned client", "assigned"),
            new(KeepAlive, SecondsText),
            new("Session expiry", SecondsText),
            new("Receive maximum", CountText),
            new("Maximum packet size", "1,000 bytes"),
            new("Topic alias maximum", CountText),
            new("Authentication method", Method),
            new("Authentication data", Mask),
            new("Response information", "answers/"),
            new("Other broker", "other:1883"),
            SiteField);
    }

    /// <summary>Checks the details of subscription requests.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SubscriptionRequestsShowFiltersAsync()
    {
        List<MqttUserProperty> properties = [CreateSite()];
        var subscribe = new MqttSubscribePacket
        {
            PacketIdentifier = 1,
            SubscriptionIdentifier = Count,
            TopicFilters = [new() { Topic = "a/#", NoLocal = true, RetainAsPublished = true }, new() { Topic = "b" }],
            UserProperties = properties,
        };
        var entry = Read(subscribe);
        await Assert.That(entry.Topic).IsEqualTo("a/#, b");
        await Assert.That(entry.QualityOfService).IsEqualTo("0, 0");
        await AssertFieldsAsync(
            PacketDetails.GetFields(entry),
            new("Topic filter", "a/#, QoS 0, no local, retain as published, SendAtSubscribe"),
            new("Topic filter", "b, QoS 0, SendAtSubscribe"),
            new("Subscription identifier", CountText),
            SiteField);
        var unsubscribe = Read(new MqttUnsubscribePacket { PacketIdentifier = 1, TopicFilters = ["a/#", "b"], UserProperties = properties });
        await AssertFieldsAsync(PacketDetails.GetFields(unsubscribe), new("Topic filters", "a/#, b"), SiteField);
    }

    /// <summary>Checks the details of packets whose main content is a reason code.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task AcknowledgementsShowReasonAndPropertiesAsync()
    {
        List<MqttUserProperty> properties = [CreateSite()];
        MqttPacket[] packets =
        [
            new MqttPubAckPacket { PacketIdentifier = 1, UserProperties = properties },
            new MqttPubRecPacket { PacketIdentifier = 1, UserProperties = properties },
            new MqttPubRelPacket { PacketIdentifier = 1, UserProperties = properties },
            new MqttPubCompPacket { PacketIdentifier = 1, UserProperties = properties },
            new MqttSubAckPacket { PacketIdentifier = 1, ReasonCodes = [MqttSubscribeReasonCode.GrantedQoS0], UserProperties = properties },
            new MqttUnsubAckPacket { PacketIdentifier = 1, ReasonCodes = [MqttUnsubscribeReasonCode.Success], UserProperties = properties },
            new MqttDisconnectPacket { UserProperties = properties, SessionExpiryInterval = 1, ServerReference = "other" },
            new MqttAuthPacket { AuthenticationMethod = Method, UserProperties = properties },
        ];
        foreach (var packet in packets)
        {
            var fields = PacketDetails.GetFields(Read(packet));
            await Assert.That(fields).Contains(SiteField);
            await Assert.That(string.Join(' ', fields)).Contains("(0x0");
        }

        var ping = PacketDetails.GetFields(Read(new MqttPingReqPacket()));
        await Assert.That(ping[^1].Name).IsEqualTo("Size");
        await Assert.That(PacketDetails.GetHexView(Read(new MqttPingReqPacket()))).IsEmpty();
    }

    /// <summary>Checks that details contain the expected rows.</summary>
    /// <param name="fields">The details.</param>
    /// <param name="expected">The expected rows.</param>
    /// <returns>The asynchronous assertions.</returns>
    private static async Task AssertFieldsAsync(IReadOnlyList<PacketField> fields, params PacketField[] expected)
    {
        foreach (var field in expected)
        {
            await Assert.That(fields).Contains(field);
        }
    }

    /// <summary>Creates a user property.</summary>
    /// <returns>The property.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttUserProperty CreateSite() => new(SiteName, "north"u8.ToArray());

    /// <summary>Reads a packet received by the broker.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The entry.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static PacketEntry Read(MqttPacket packet) =>
        new BrokerPacketReader(new()).Read(new(DateTimeOffset.UnixEpoch, MqttPacketFlowDirection.Inbound, PacketFactory.ClientId, packet));
}
