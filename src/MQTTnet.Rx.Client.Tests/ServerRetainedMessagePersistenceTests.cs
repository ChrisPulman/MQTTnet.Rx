// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
using ServerCreate = MQTTnet.Rx.Server.Reactive.Create;
#else
using MQTTnet.Rx.Server;
using ServerCreate = MQTTnet.Rx.Server.Create;
#endif
using MQTTnet.Server;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that retained messages survive a broker restart.</summary>
public sealed class ServerRetainedMessagePersistenceTests
{
    /// <summary>The topic of the first retained message.</summary>
    private const string FirstTopic = "retained/first";

    /// <summary>The topic of the second retained message.</summary>
    private const string SecondTopic = "retained/second";

    /// <summary>The expiry interval of the retained messages.</summary>
    private const uint ExpiryInterval = 99;

    /// <summary>The payload of the retained messages.</summary>
    private static readonly byte[] Payload = [1, 2, 3];

    /// <summary>The correlation data of the retained messages.</summary>
    private static readonly byte[] CorrelationData = [4, 5];

    /// <summary>Verifies that a restarted broker serves every property of a retained message.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RestartedBroker_RestoresEveryRetainedPropertyAsync()
    {
        using var directory = new TemporaryDirectory();
        var servers = CreateServers(directory.FullPath);
        var first = await ServerTestSupport.StartAsync(servers);
        await first.Server.UpdateRetainedMessageAsync(CreateMessage(FirstTopic));
        first.Subscription.Dispose();

        var second = await ServerTestSupport.StartAsync(servers);
        var restored = await second.Server.GetRetainedMessageAsync(FirstTopic);
        second.Subscription.Dispose();

        await Assert.That(restored).IsNotNull();
        await Assert.That(restored.Payload.ToArray()).IsEquivalentTo(Payload);
        await Assert.That(restored.CorrelationData).IsEquivalentTo(CorrelationData);
        await Assert.That(restored.ContentType).IsEqualTo("application/octet-stream");
        await Assert.That(restored.ResponseTopic).IsEqualTo("retained/response");
        await Assert.That(restored.MessageExpiryInterval).IsEqualTo(ExpiryInterval);
        await Assert.That(restored.PayloadFormatIndicator).IsEqualTo(MqttPayloadFormatIndicator.CharacterData);
        await Assert.That(restored.QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.AtLeastOnce);
        await Assert.That(restored.Retain).IsTrue();
        await Assert.That(restored.UserProperties).Count().IsEqualTo(1);
        await Assert.That(restored.UserProperties[0].Name).IsEqualTo("site");
        await Assert.That(restored.UserProperties[0].ReadValueAsString()).IsEqualTo("north");
    }

    /// <summary>Verifies that removed and cleared retained messages stay removed after a restart.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RestartedBroker_ForgetsRemovedAndClearedMessagesAsync()
    {
        using var directory = new TemporaryDirectory();
        var servers = CreateServers(directory.FullPath);
        var first = await ServerTestSupport.StartAsync(servers);
        await first.Server.UpdateRetainedMessageAsync(CreateMessage(FirstTopic));
        await first.Server.UpdateRetainedMessageAsync(CreateMessage(SecondTopic));
        await first.Server.UpdateRetainedMessageAsync(new() { Topic = FirstTopic, Retain = true });
        first.Subscription.Dispose();

        var second = await ServerTestSupport.StartAsync(servers);
        var afterRemoval = await second.Server.GetRetainedMessagesAsync();
        await second.Server.DeleteRetainedMessagesAsync();
        second.Subscription.Dispose();

        var third = await ServerTestSupport.StartAsync(servers);
        var afterClear = await third.Server.GetRetainedMessagesAsync();
        third.Subscription.Dispose();

        await Assert.That(afterRemoval).Count().IsEqualTo(1);
        await Assert.That(afterRemoval[0].Topic).IsEqualTo(SecondTopic);
        await Assert.That(afterClear).IsEmpty();
    }

    /// <summary>Verifies that the asynchronous factory restores messages after a restart.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RestartedAsynchronousBroker_RestoresMessagesAsync()
    {
        using var directory = new TemporaryDirectory();
        var servers = ServerCreate.MqttServerWithRetainedMessagesSignal(
            static builder => builder.WithoutDefaultEndpoint().Build(),
            directory.GetPath("created-on-demand"));
        var first = await ServerTestSupport.StartAsync(servers);
        await first.Server.UpdateRetainedMessageAsync(CreateMessage(FirstTopic));
        await first.Subscription.DisposeAsync();

        var second = await ServerTestSupport.StartAsync(servers);
        var restored = await second.Server.GetRetainedMessagesAsync();
        await second.Subscription.DisposeAsync();

        await Assert.That(restored).Count().IsEqualTo(1);
    }

    /// <summary>Verifies that a subscriber that stops and starts the running broker keeps the newest messages.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RestartedServerInstance_KeepsNewestMessagesAsync()
    {
        using var directory = new TemporaryDirectory();
        var (server, subscription) = await ServerTestSupport.StartAsync(CreateServers(directory.FullPath));
        using var lifetime = subscription;
        await server.UpdateRetainedMessageAsync(CreateMessage(FirstTopic));

        await server.StopAsync(new());
        await server.StartAsync();
        var restored = await server.GetRetainedMessagesAsync();

        await Assert.That(restored).Count().IsEqualTo(1);
        await Assert.That(restored[0].Topic).IsEqualTo(FirstTopic);
    }

    /// <summary>Verifies that the model survives JSON serialization by its users.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RetainedMessageModel_RoundTripsThroughJsonAsync()
    {
        MqttRetainedMessageModel[] models = [MqttRetainedMessageModel.Create(CreateMessage(FirstTopic))];

        var restored = JsonSerializer.Deserialize<List<MqttRetainedMessageModel>>(JsonSerializer.Serialize(models));

        await Assert.That(restored).Count().IsEqualTo(1);
        var message = restored![0].ToApplicationMessage();
        await Assert.That(message.UserProperties).IsEquivalentTo(models[0].UserProperties!);
    }

    /// <summary>Creates a broker factory that stores its retained messages in a directory.</summary>
    /// <param name="directory">The store directory.</param>
    /// <returns>The server factory sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(MqttServer Server, MqttServerSession Disposable)> CreateServers(string directory) =>
        ServerCreate.MqttServerWithRetainedMessages(
            static builder => builder.WithoutDefaultEndpoint().Build(),
            directory);

    /// <summary>Creates a retained message that uses every persisted property.</summary>
    /// <param name="topic">The message topic.</param>
    /// <returns>The retained message.</returns>
    private static MqttApplicationMessage CreateMessage(string topic) => new()
    {
        Topic = topic,
        PayloadSegment = new(Payload),
        ContentType = "application/octet-stream",
        ResponseTopic = "retained/response",
        CorrelationData = CorrelationData,
        MessageExpiryInterval = ExpiryInterval,
        PayloadFormatIndicator = MqttPayloadFormatIndicator.CharacterData,
        QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce,
        Retain = true,
        UserProperties = [new MqttUserProperty("site", new ReadOnlyMemory<byte>("north"u8.ToArray()))],
    };
}
