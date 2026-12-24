// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Text.Json;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the retained-message file.</summary>
public sealed class ServerRetainedMessageStoreTests
{
    /// <summary>The name of the retained-message file.</summary>
    private const string StoreFileName = "RetainedMessages.json";

    /// <summary>The number of stored messages that have a topic.</summary>
    private const int StoredCount = 2;

    /// <summary>The topic of the stored message.</summary>
    private const string Topic = "retained/topic";

    /// <summary>A file with every property shape the library has written, entries without a topic and an unknown property.</summary>
    private const string StoredJson =
        """
        [
          {
            "ContentType": "text/plain",
            "CorrelationData": "BAU=",
            "Payload": "AQID",
            "PayloadFormatIndicator": 1,
            "QualityOfServiceLevel": 2,
            "ResponseTopic": "retained/response",
            "Topic": "retained/topic",
            "UserProperties": [
              { "Name": "buffer", "ValueBuffer": "bm9ydGg=", "Value": "north" },
              { "Name": "text", "Value": "south", "Other": { "Nested": [1] } },
              { "Name": "empty" }
            ]
          },
          null,
          { "Payload": "AQID" },
          { "Topic": "retained/plain", "Payload": "AQID", "UserProperties": null }
        ]
        """;

    /// <summary>The stored payload.</summary>
    private static readonly byte[] Payload = [1, 2, 3];

    /// <summary>The stored correlation data.</summary>
    private static readonly byte[] CorrelationData = [4, 5];

    /// <summary>Verifies that a file without expiry intervals and with text values is still read.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Load_ReadsExistingFileShapeAsync()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileMqttRetainedMessageStore(directory.GetPath(StoreFileName));
        await File.WriteAllTextAsync(store.FilePath, StoredJson);

        var messages = await store.LoadAsync(CancellationToken.None);

        await Assert.That(messages).Count().IsEqualTo(StoredCount);
        var message = messages[0];
        await Assert.That(message.Topic).IsEqualTo(Topic);
        await Assert.That(message.Payload.ToArray()).IsEquivalentTo(Payload);
        await Assert.That(message.CorrelationData).IsEquivalentTo(CorrelationData);
        await Assert.That(message.QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
        await Assert.That(message.PayloadFormatIndicator).IsEqualTo(MqttPayloadFormatIndicator.CharacterData);
        await Assert.That(message.MessageExpiryInterval).IsEqualTo(0U);
        await Assert.That(message.UserProperties.ConvertAll(static property => property.ReadValueAsString()))
            .IsEquivalentTo(["north", "south", string.Empty]);
        await Assert.That(messages[1].UserProperties).IsNull();
    }

    /// <summary>Verifies that a missing file and a JSON null hold no messages.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Load_ReturnsNothingWithoutStoredMessagesAsync()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileMqttRetainedMessageStore(directory.GetPath(StoreFileName));

        var missing = await store.LoadAsync(CancellationToken.None);
        await File.WriteAllTextAsync(store.FilePath, "null");
        var nothing = await store.LoadAsync(CancellationToken.None);

        await Assert.That(missing).IsEmpty();
        await Assert.That(nothing).IsEmpty();
        await Assert.That(File.Exists(store.FilePath)).IsTrue();
    }

    /// <summary>Verifies that an unreadable file is kept under another name and does not block later saves.</summary>
    /// <param name="content">The unreadable content.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments("[{\"Topic\":\"retained/topic\",\"Payl")]
    [Arguments("[{\"Topic\":\"retained/topic\",\"UserProperties\":{}}]")]
    [Arguments("[{\"Topic\":\"retained/topic\",\"UserProperties\":[1]}]")]
    [Arguments("[{\"Topic\":\"retained/topic\",\"UserProperties\":[{\"Value\":\"north\"}]}]")]
    [Arguments("[{\"Topic\":\"retained/topic\",\"UserProperties\":[{\"Name\":\"site\",\"ValueBuffer\":\"?\"}]}]")]
    public async Task Load_KeepsUnreadableFileAsideAsync(string content)
    {
        using var directory = new TemporaryDirectory();
        var store = new FileMqttRetainedMessageStore(directory.GetPath(StoreFileName));
        await File.WriteAllTextAsync(store.FilePath, content);

        var messages = await store.LoadAsync(CancellationToken.None);
        await store.SaveAsync([new() { Topic = Topic, PayloadSegment = new(Payload) }], CancellationToken.None);
        var saved = await store.LoadAsync(CancellationToken.None);

        await Assert.That(messages).IsEmpty();
        await Assert.That(saved).Count().IsEqualTo(1);
        var unreadable = Directory.GetFiles(directory.FullPath, "*.unreadable");
        await Assert.That(unreadable).Count().IsEqualTo(1);
        await Assert.That(await File.ReadAllTextAsync(unreadable[0])).IsEqualTo(content);
    }

    /// <summary>Verifies that an interrupted save keeps the previous file and leaves no temporary file.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Save_KeepsPreviousFileWhenInterruptedAsync()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileMqttRetainedMessageStore(directory.GetPath("nested", StoreFileName));
        await store.SaveAsync([new() { Topic = Topic, PayloadSegment = new(Payload) }], CancellationToken.None);

        await Assert.That(async () => await store.SaveAsync([], new(true))).Throws<OperationCanceledException>();

        var messages = await store.LoadAsync(CancellationToken.None);
        await Assert.That(messages).Count().IsEqualTo(1);
        await Assert.That(Directory.GetFiles(Path.GetDirectoryName(store.FilePath)!)).IsEquivalentTo([store.FilePath]);
    }

    /// <summary>Verifies the argument checks of the store and the converter.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task StoreAndConverter_RejectMissingArgumentsAsync()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileMqttRetainedMessageStore(directory.GetPath(StoreFileName));
        var converter = new MqttUserPropertiesJsonConverter();
        await using var writer = new Utf8JsonWriter(Stream.Null);

        await Assert.That(static () => new FileMqttRetainedMessageStore(" ")).Throws<ArgumentException>();
        await Assert.That(async () => await store.SaveAsync(null!, CancellationToken.None)).Throws<ArgumentNullException>();
        await Assert.That(() => converter.Write(null!, [], JsonSerializerOptions.Default)).Throws<ArgumentNullException>();
        await Assert.That(() => converter.Write(writer, null!, JsonSerializerOptions.Default)).Throws<ArgumentNullException>();
        await Assert.That(new MqttRetainedMessageModel { UserProperties = [CreateProperty()] }.UserProperties).Count().IsEqualTo(1);
    }

    /// <summary>Creates a user property.</summary>
    /// <returns>The user property.</returns>
    private static MqttUserProperty CreateProperty() => new("site", new ReadOnlyMemory<byte>(Payload));
}
