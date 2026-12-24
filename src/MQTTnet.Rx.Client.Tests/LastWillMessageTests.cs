// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies Last Will configuration from complete messages and JSON metadata.</summary>
public sealed class LastWillMessageTests
{
    /// <summary>The topic of the Last Will.</summary>
    private const string Topic = "clients/pump/status";

    /// <summary>The text payload of the Last Will.</summary>
    private const string Payload = "offline";

    /// <summary>The content type of the Last Will.</summary>
    private const string ContentType = "text/plain";

    /// <summary>The response topic of the Last Will.</summary>
    private const string ResponseTopic = "answers";

    /// <summary>The address of the broker.</summary>
    private const string Host = "127.0.0.1";

    /// <summary>A number of seconds.</summary>
    private const uint Seconds = 90;

    /// <summary>A payload that is serialized as JSON.</summary>
    private const int Number = 42;

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The JSON metadata of a number.</summary>
    private static readonly JsonTypeInfo<int> NumberTypeInfo =
        JsonMetadataServices.CreateValueInfo<int>(new() { TypeInfoResolver = JsonTypeInfoResolver.Combine() }, JsonMetadataServices.Int32Converter);

    /// <summary>A message without a topic.</summary>
    private static readonly MqttApplicationMessage NamelessMessage = new();

    /// <summary>Verifies all message properties become Last Will options.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task WithLastWillCopiesMessageAsync()
    {
        var options = CreateBuilder().WithLastWill(CreateMessage()).Build();

        await Assert.That(options.WillTopic).IsEqualTo(Topic);
        await Assert.That(Encoding.UTF8.GetString(options.WillPayload)).IsEqualTo(Payload);
        await Assert.That(options.WillQualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.AtLeastOnce);
        await Assert.That(options.WillRetain).IsTrue();
        await Assert.That(options.WillContentType).IsEqualTo(ContentType);
        await Assert.That(options.WillResponseTopic).IsEqualTo(ResponseTopic);
        await Assert.That(options.WillCorrelationData).IsEquivalentTo((byte[])[1]);
        await Assert.That(options.WillMessageExpiryInterval).IsEqualTo(Seconds);
        await Assert.That(options.WillPayloadFormatIndicator).IsEqualTo(MqttPayloadFormatIndicator.CharacterData);
        await Assert.That(options.WillUserProperties[0].ReadValueAsString()).IsEqualTo("north");
        await Assert.That(options.WillDelayInterval).IsEqualTo(0U);
    }

    /// <summary>Verifies a plain message works with MQTT 3.1.1, which has no message properties.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task WithLastWillSupportsOlderProtocolAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(Host, broker.Port)
            .WithProtocolVersion(MqttProtocolVersion.V311)
            .WithLastWill(new MqttApplicationMessage { Topic = Topic })
            .Build();
        var result = await broker.BridgeClient.ConnectAsync(options);

        await Assert.That(result.ResultCode).IsEqualTo(MqttClientConnectResultCode.Success);
        await Assert.That(options.WillPayload).IsEmpty();
    }

    /// <summary>Verifies subscribers receive the complete Last Will.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task BrokerPublishesCompleteLastWillAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var received = broker.ProbeClient.ApplicationMessageReceived().FirstAsync(Timeout);
        _ = await broker.ProbeClient.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer(Host, broker.Port).Build());
        _ = await broker.ProbeClient.SubscribeAsync(Topic, MqttQualityOfServiceLevel.AtLeastOnce);
        using (var client = new MqttClientFactory().CreateMqttClient())
        {
            _ = await client.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer(Host, broker.Port).WithLastWill(CreateMessage()).Build());
        }

        var message = (await received).ApplicationMessage;

        await Assert.That(message.ConvertPayloadToString()).IsEqualTo(Payload);
        await Assert.That(message.ContentType).IsEqualTo(ContentType);
        await Assert.That(message.ResponseTopic).IsEqualTo(ResponseTopic);
        await Assert.That(message.PayloadFormatIndicator).IsEqualTo(MqttPayloadFormatIndicator.CharacterData);
    }

    /// <summary>Verifies intervals are rounded up, because zero has a different meaning.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task IntervalsRoundUpAsync()
    {
        var delay = TimeSpan.FromSeconds(Seconds) + TimeSpan.FromTicks(1);
        var options = CreateBuilder().WithLastWill(CreateMessage(), delay).WithLastWillExpiry(TimeSpan.FromTicks(1)).Build();

        await Assert.That(options.WillDelayInterval).IsEqualTo(Seconds + 1);
        await Assert.That(options.WillMessageExpiryInterval).IsEqualTo(1U);
        await Assert.That(CreateBuilder().WithLastWill(CreateMessage(), TimeSpan.Zero).Build().WillDelayInterval).IsEqualTo(0U);
    }

    /// <summary>Verifies single properties can be added to an existing Last Will.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PropertiesExtendLastWillAsync()
    {
        var options = CreateBuilder()
            .WithLastWill(Topic, Payload)
            .WithLastWillResponseTopic("reply")
            .WithLastWillPayloadFormat(MqttPayloadFormatIndicator.CharacterData)
            .WithLastWillExpiry(TimeSpan.FromSeconds(Seconds))
            .Build();

        await Assert.That(options.WillTopic).IsEqualTo(Topic);
        await Assert.That(options.WillResponseTopic).IsEqualTo("reply");
        await Assert.That(options.WillPayloadFormatIndicator).IsEqualTo(MqttPayloadFormatIndicator.CharacterData);
        await Assert.That(options.WillMessageExpiryInterval).IsEqualTo(Seconds);
    }

    /// <summary>Verifies JSON payloads are written with the supplied metadata.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task WithLastWillJsonUsesTypeInfoAsync()
    {
        var defaults = CreateBuilder().WithLastWillJson(Topic, Number, NumberTypeInfo).Build();
        var custom = CreateBuilder().WithLastWillJson(Topic, Number, NumberTypeInfo, MqttQualityOfServiceLevel.AtMostOnce, false).Build();

        await Assert.That(Encoding.UTF8.GetString(defaults.WillPayload)).IsEqualTo("42");
        await Assert.That(defaults.WillQualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.AtLeastOnce);
        await Assert.That(defaults.WillRetain).IsTrue();
        await Assert.That(custom.WillQualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.AtMostOnce);
        await Assert.That(custom.WillRetain).IsFalse();
    }

    /// <summary>Verifies the presence payload equals the output of the JSON serializer.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PresenceJsonKeepsFormatAsync()
    {
        var clock = new FixedTimeProvider(DateTimeOffset.UnixEpoch.AddTicks(1));
        var options = CreateBuilder().WithPresenceLastWillJson(Topic, "pump \"é\"", MqttQualityOfServiceLevel.AtLeastOnce, clock).Build();

        await Assert.That(Encoding.UTF8.GetString(options.WillPayload)).IsEqualTo(
            JsonSerializer.Serialize(new { ClientId = "pump \"é\"", Status = Payload, Timestamp = clock.GetUtcNow().UtcDateTime }));
    }

    /// <summary>Verifies invalid arguments are rejected.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectsInvalidArgumentsAsync()
    {
        MqttClientOptionsBuilder missing = null!;
        var tooLong = TimeSpan.FromSeconds(uint.MaxValue) + TimeSpan.FromTicks(1);

        await Assert.That(() => missing.WithLastWill(CreateMessage())).Throws<ArgumentNullException>();
        await Assert.That(static () => CreateBuilder().WithLastWill(null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => CreateBuilder().WithLastWill(NamelessMessage)).Throws<ArgumentNullException>();
        await Assert.That(static () => CreateBuilder().WithLastWill(CreateMessage(), TimeSpan.FromTicks(-1))).Throws<ArgumentOutOfRangeException>();
        await Assert.That(static () => CreateBuilder().WithLastWillExpiry(TimeSpan.Zero)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => CreateBuilder().WithLastWillExpiry(tooLong)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(static () => CreateBuilder().WithLastWillResponseTopic(string.Empty)).Throws<ArgumentException>();
        await Assert.That(static () => CreateBuilder().WithLastWillJson(Topic, Number, (JsonTypeInfo<int>)null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Creates a message with a value in each property.</summary>
    /// <returns>The message.</returns>
    private static MqttApplicationMessage CreateMessage() => new()
    {
        Topic = Topic,
        Payload = new("offline"u8.ToArray()),
        QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce,
        Retain = true,
        ContentType = ContentType,
        ResponseTopic = ResponseTopic,
        CorrelationData = [1],
        MessageExpiryInterval = Seconds,
        PayloadFormatIndicator = MqttPayloadFormatIndicator.CharacterData,
        UserProperties = [new("site", "north"u8.ToArray())],
    };

    /// <summary>Creates an options builder with an endpoint.</summary>
    /// <returns>The options builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptionsBuilder CreateBuilder() => new MqttClientOptionsBuilder().WithTcpServer(Host);
}
