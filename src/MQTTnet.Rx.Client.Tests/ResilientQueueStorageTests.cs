// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the queue storages of the package.</summary>
public sealed class ResilientQueueStorageTests
{
    /// <summary>The topic of the first message.</summary>
    private const string First = "storage/first";

    /// <summary>The topic of the second message.</summary>
    private const string Second = "storage/second";

    /// <summary>The expiry interval of the complete message in seconds.</summary>
    private const uint ExpiryInterval = 60;

    /// <summary>The topic alias of the complete message.</summary>
    private const ushort TopicAlias = 3;

    /// <summary>The number of messages in a queue with both topics.</summary>
    private const int TwoMessages = 2;

    /// <summary>The reason that keeps a client offline.</summary>
    private static readonly InvalidOperationException Outage = new("scripted outage");

    /// <summary>A stored message keeps every property that MQTT sends.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FileStorage_KeepsEveryMessagePropertyAsync()
    {
        using var folder = new StorageFolder();
        var enqueuedAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(First)
            .WithPayload([0, 1, byte.MaxValue])
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.ExactlyOnce)
            .WithRetainFlag()
            .WithPayloadFormatIndicator(MqttPayloadFormatIndicator.CharacterData)
            .WithContentType("application/json")
            .WithResponseTopic("storage/response")
            .WithCorrelationData([1, 0])
            .WithMessageExpiryInterval(ExpiryInterval)
            .WithTopicAlias(TopicAlias)
            .WithUserProperty("name", "value"u8.ToArray())
            .WithUserProperty("empty", ReadOnlyMemory<byte>.Empty)
            .Build();
        var queued = new ResilientMqttApplicationMessage { ApplicationMessage = message, EnqueuedAt = enqueuedAt };

        await new FileResilientMqttClientStorage(folder.FilePath).SaveQueuedMessagesAsync([queued, Support.CreateMessage(Second)]);
        var loaded = await new FileResilientMqttClientStorage(folder.FilePath).LoadQueuedMessagesAsync();

        await Assert.That(loaded.Count).IsEqualTo(TwoMessages);
        await Assert.That(loaded[0].Id).IsEqualTo(queued.Id);
        await Assert.That(loaded[0].EnqueuedAt).IsEqualTo(enqueuedAt);
        var restored = loaded[0].ApplicationMessage!;
        await Assert.That(restored.Topic).IsEqualTo(First);
        await Assert.That(Convert.ToHexString(restored.Payload.ToArray())).IsEqualTo("0001FF");
        await Assert.That(restored.QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
        await Assert.That(restored.Retain).IsTrue();
        await Assert.That(restored.PayloadFormatIndicator).IsEqualTo(MqttPayloadFormatIndicator.CharacterData);
        await Assert.That(restored.ContentType).IsEqualTo(message.ContentType);
        await Assert.That(restored.ResponseTopic).IsEqualTo(message.ResponseTopic);
        await Assert.That(Convert.ToHexString(restored.CorrelationData)).IsEqualTo("0100");
        await Assert.That(restored.MessageExpiryInterval).IsEqualTo(message.MessageExpiryInterval);
        await Assert.That(restored.TopicAlias).IsEqualTo(message.TopicAlias);
        await Assert.That(string.Join(';', restored.UserProperties.ConvertAll(DescribeProperty))).IsEqualTo("name=value;empty=");
        await Assert.That(loaded[1].ApplicationMessage!.Topic).IsEqualTo(Second);
        await Assert.That(loaded[1].ApplicationMessage!.UserProperties).IsNull();
    }

    /// <summary>A message with an empty identifier does not make the file unreadable.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FileStorage_KeepsAnEmptyIdentifierAsync()
    {
        using var folder = new StorageFolder();
        var storage = new FileResilientMqttClientStorage(folder.FilePath);
        var message = Support.CreateMessage(First);
        message.Id = Guid.Empty;

        await storage.SaveQueuedMessagesAsync([message, Support.CreateMessage(Second)]);
        var loaded = await storage.LoadQueuedMessagesAsync();

        await Assert.That(loaded.Count).IsEqualTo(TwoMessages);
        await Assert.That(loaded[0].Id).IsEqualTo(Guid.Empty);
        await Assert.That(storage.UnreadableFilePath).IsNull();
    }

    /// <summary>A save replaces the file completely and leaves no temporary file.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FileStorage_ReplacesTheWholeFileAsync()
    {
        using var folder = new StorageFolder();
        var storage = new FileResilientMqttClientStorage(folder.FilePath);
        await Assert.That((await storage.LoadQueuedMessagesAsync()).Count).IsEqualTo(0);

        await storage.SaveQueuedMessagesAsync([Support.CreateMessage(First), Support.CreateMessage(Second)]);
        await storage.SaveQueuedMessagesAsync([Support.CreateMessage(Second)]);

        var loaded = await storage.LoadQueuedMessagesAsync();
        await Assert.That(loaded.Count).IsEqualTo(1);
        await Assert.That(loaded[0].ApplicationMessage!.Topic).IsEqualTo(Second);
        await Assert.That(string.Join(',', folder.GetFiles())).IsEqualTo(storage.FilePath);
        await Assert.That(storage.UnreadableFilePath).IsNull();
    }

    /// <summary>A failed save keeps the previous queue.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FileStorage_KeepsTheOldQueueWhenASaveFailsAsync()
    {
        using var folder = new StorageFolder();
        var storage = new FileResilientMqttClientStorage(folder.FilePath);
        await storage.SaveQueuedMessagesAsync([Support.CreateMessage(First)]);

        // A folder with the name of the temporary file makes the write fail.
        _ = Directory.CreateDirectory($"{storage.FilePath}.tmp");
        await Assert.That(async () => await storage.SaveQueuedMessagesAsync([Support.CreateMessage(Second)])).Throws<UnauthorizedAccessException>();

        await Assert.That((await storage.LoadQueuedMessagesAsync())[0].ApplicationMessage!.Topic).IsEqualTo(First);
    }

    /// <summary>An unreadable file is renamed, so that the next save does not destroy it.</summary>
    /// <param name="content">The file content.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("")]
    [Arguments("null")]
    [Arguments("{ \"Version\": 1, \"Messages\": [")]
    [Arguments("{ \"Version\": 1 }")]
    [Arguments("{ \"Version\": 1, \"Messages\": [null] }")]
    [Arguments("{ \"Version\": 2, \"Messages\": [] }")]
    [Arguments("{ \"Version\": 1, \"Messages\": [{ \"Id\": \"not-an-id\", \"Topic\": \"storage\" }] }")]
    public async Task FileStorage_SetsAnUnreadableFileAsideAsync(string content)
    {
        using var folder = new StorageFolder();
        var storage = new FileResilientMqttClientStorage(folder.FilePath);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(storage.FilePath)!);
        await File.WriteAllTextAsync(storage.FilePath, content);

        var loaded = await storage.LoadQueuedMessagesAsync();
        await storage.SaveQueuedMessagesAsync([Support.CreateMessage(First)]);

        await Assert.That(loaded.Count).IsEqualTo(0);
        await Assert.That(await File.ReadAllTextAsync(storage.UnreadableFilePath!)).IsEqualTo(content);
        await Assert.That((await storage.LoadQueuedMessagesAsync()).Count).IsEqualTo(1);
    }

    /// <summary>Messages of a stopped process are published by the next one.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FileStorage_DeliversTheQueueOfAnEarlierClientAsync()
    {
        using var folder = new StorageFolder();
        var options = CreateFileOptions(folder.FilePath);
        using (var offlineTransport = new ScriptedMqttClient { ConnectHandler = static (_, _) => Task.FromException<MqttClientConnectResult>(Outage) })
        {
            using var offlineClient = Support.CreateClient(offlineTransport);
            await offlineClient.StartAsync(options);
            await offlineClient.EnqueueAsync(Support.CreateMessage(First));
            await offlineClient.EnqueueAsync(Support.CreateMessage(Second));
        }

        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        await client.StartAsync(options);
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo($"{First},{Second}");
        await Assert.That((await options.Storage!.LoadQueuedMessagesAsync()).Count).IsEqualTo(0);
    }

    /// <summary>The storages reject missing arguments.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Storages_RejectMissingArgumentsAsync()
    {
        using var folder = new StorageFolder();
        await Assert.That(static () => new FileResilientMqttClientStorage(" ")).Throws<ArgumentException>();
        await Assert.That(async () => await new FileResilientMqttClientStorage(folder.FilePath).SaveQueuedMessagesAsync(null!)).Throws<ArgumentNullException>();
        await Assert.That(static async () => await new InMemoryResilientMqttClientStorage().SaveQueuedMessagesAsync(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>The memory storage returns independent copies of the queue.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task InMemoryStorage_ReturnsCopiesAsync()
    {
        var storage = new InMemoryResilientMqttClientStorage();
        List<ResilientMqttApplicationMessage> messages = [Support.CreateMessage(First)];
        await storage.SaveQueuedMessagesAsync(messages);
        messages.Clear();
        (await storage.LoadQueuedMessagesAsync()).Clear();

        await Assert.That(storage.Count).IsEqualTo(1);
        await Assert.That((await storage.LoadQueuedMessagesAsync())[0].ApplicationMessage!.Topic).IsEqualTo(First);
    }

    /// <summary>Creates options with a file storage.</summary>
    /// <param name="filePath">The file.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ResilientMqttClientOptions CreateFileOptions(string filePath) => new ResilientMqttClientOptionsBuilder()
        .WithClientOptions(static client => client.WithTcpServer("scripted-broker"))
        .WithFileStorage(filePath)
        .Build();

    /// <summary>Describes a user property.</summary>
    /// <param name="property">The user property.</param>
    /// <returns>The name and value.</returns>
    private static string DescribeProperty(MqttUserProperty property) => $"{property.Name}={Encoding.UTF8.GetString(property.ValueBuffer.Span)}";

    /// <summary>Provides a file path in a folder that does not exist yet and deletes the folder.</summary>
    private sealed class StorageFolder : IDisposable
    {
        /// <summary>The folder.</summary>
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"mqtt-queue-{Guid.NewGuid():N}");

        /// <summary>Gets the path of the queue file.</summary>
        internal string FilePath => Path.Combine(_path, "queue", "messages.json");

        /// <inheritdoc/>
        public void Dispose()
        {
            if (Directory.Exists(_path))
            {
                Directory.Delete(_path, true);
            }
        }

        /// <summary>Gets all files of the folder.</summary>
        /// <returns>The full paths.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal string[] GetFiles() => Directory.GetFiles(_path, "*", SearchOption.AllDirectories);
    }
}
