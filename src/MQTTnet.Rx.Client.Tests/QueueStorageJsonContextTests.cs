// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using MQTTnet.Protocol;
#if REACTIVE_SHIM
using MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
using MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the JSON contract of the queue file.</summary>
public sealed class QueueStorageJsonContextTests
{
    /// <summary>The topic of the stored message.</summary>
    private const string Topic = "plant/speed";

    /// <summary>The expiry interval of the stored message in seconds.</summary>
    private const uint ExpiryInterval = 60;

    /// <summary>The topic alias of the stored message.</summary>
    private const ushort TopicAlias = 7;

    /// <summary>A message in which no value is the default of its type.</summary>
    private static readonly StoredMessage Message = new()
    {
        Id = new("0f8fad5b-d9cb-469f-a165-70867728950e"),
        Topic = Topic,
        EnqueuedAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
        Payload = [1, byte.MaxValue],
        QualityOfServiceLevel = MqttQualityOfServiceLevel.ExactlyOnce,
        Retain = true,
        PayloadFormatIndicator = MqttPayloadFormatIndicator.CharacterData,
        ContentType = "text/plain",
        ResponseTopic = "plant/answer",
        CorrelationData = [2],
        MessageExpiryInterval = ExpiryInterval,
        TopicAlias = TopicAlias,
        UserProperties = [new() { Name = "unit", Value = [3] }],
    };

    /// <summary>A queue with the message.</summary>
    private static readonly StoredMessageQueue Queue = new() { Version = StoredMessageQueue.CurrentVersion, Messages = [Message] };

    /// <summary>A context whose options replace the converters of the values.</summary>
    private static readonly QueueStorageJsonContext ReplacedValues = new(new()
    {
        Converters =
        {
            new JsonStringEnumConverter<MqttQualityOfServiceLevel>(),
            new NullConverter<MqttPayloadFormatIndicator>(),
            new NullConverter<bool>(),
            new NullConverter<byte[]>(),
            new NullConverter<DateTimeOffset>(),
            new NullConverter<DateTimeOffset?>(),
            new NullConverter<Guid>(),
            new NullConverter<int>(),
            new NullConverter<string>(),
            new NullConverter<uint>(),
            new NullConverter<ushort>(),
        },
    });

    /// <summary>A context whose options replace the converters of the described classes.</summary>
    private static readonly QueueStorageJsonContext ReplacedClasses = new(new()
    {
        Converters =
        {
            new NullConverter<StoredMessage>(),
            new NullConverter<StoredMessage?[]>(),
            new NullConverter<StoredMessageQueue>(),
            new NullConverter<StoredUserProperty>(),
            new NullConverter<StoredUserProperty[]>(),
        },
    });

    /// <summary>A context whose options contain a factory without converters.</summary>
    private static readonly QueueStorageJsonContext Unusable = new(new() { Converters = { new EmptyConverterFactory() } });

    /// <summary>Checks that the file format keeps every value under the name of its member.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task QueueKeepsEveryValueAsync()
    {
        var typeInfo = QueueStorageJsonContext.Default.StoredMessageQueue;
        var json = JsonSerializer.Serialize(Queue, typeInfo);
        var restored = JsonSerializer.Deserialize(json, typeInfo)!;

        await Assert.That(json).StartsWith("{\"Version\":1,\"Messages\":[{\"Id\":\"0f8fad5b-d9cb-469f-a165-70867728950e\",\"Topic\":\"plant/speed\"");
        await Assert.That(JsonSerializer.Serialize(restored, typeInfo)).IsEqualTo(json);
        await Assert.That(restored.Messages[0]!.EnqueuedAt).IsEqualTo(Message.EnqueuedAt);
        await Assert.That(JsonSerializer.Serialize(null!, typeInfo)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Serialize(null!, QueueStorageJsonContext.Default.StoredMessage)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Serialize(null!, QueueStorageJsonContext.Default.StoredUserProperty)).IsEqualTo("null");
    }

    /// <summary>Checks that the metadata of every property reads, writes and names the matching member.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MetadataMatchesMembersAsync()
    {
        await VerifyMetadataAsync(QueueStorageJsonContext.Default.StoredMessageQueue, Queue, new() { Version = 0, Messages = [] });
        await VerifyMetadataAsync(QueueStorageJsonContext.Default.StoredMessage, Message, new() { Id = Guid.Empty, Topic = string.Empty, Payload = [] });
        await VerifyMetadataAsync(QueueStorageJsonContext.Default.StoredUserProperty, Message.UserProperties![0], new() { Name = string.Empty, Value = [] });
    }

    /// <summary>Checks which types the context describes.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ContextDescribesOnlyQueueTypesAsync()
    {
        var context = new QueueStorageJsonContext();
        JsonTypeInfo[] described =
        [
            context.Boolean,
            context.ByteArray,
            context.DateTimeOffset,
            context.Guid,
            context.Int32,
            context.MqttPayloadFormatIndicator,
            context.MqttQualityOfServiceLevel,
            context.NullableDateTimeOffset,
            context.StoredMessage,
            context.StoredMessageArray,
            context.StoredMessageQueue,
            context.StoredUserProperty,
            context.StoredUserPropertyArray,
            context.String,
            context.UInt16,
            context.UInt32,
        ];
        foreach (var typeInfo in described)
        {
            await Assert.That(context.GetTypeInfo(typeInfo.Type)).IsSameReferenceAs(typeInfo);
        }

        await Assert.That(context.GetTypeInfo(typeof(Uri))).IsNull();
    }

    /// <summary>Checks that converters in the options replace the generated ones.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OptionsCanReplaceConvertersAsync()
    {
        var json = JsonSerializer.Serialize(Queue, ReplacedValues.StoredMessageQueue);
        await Assert.That(json).Contains("\"Version\":null");
        await Assert.That(json).Contains("\"QualityOfServiceLevel\":\"ExactlyOnce\"");
        await Assert.That(json).Contains("\"Topic\":null");
        await Assert.That(ReplacedValues.DateTimeOffset.Converter).IsTypeOf<NullConverter<DateTimeOffset>>();

        await Assert.That(JsonSerializer.Serialize(Queue, ReplacedClasses.StoredMessageQueue)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Serialize(Message, ReplacedClasses.StoredMessage)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Serialize([Message], ReplacedClasses.StoredMessageArray)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Serialize(Message.UserProperties![0], ReplacedClasses.StoredUserProperty)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Serialize(Message.UserProperties, ReplacedClasses.StoredUserPropertyArray)).IsEqualTo("null");
    }

    /// <summary>Checks that unusable converters are reported.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnusableConvertersAreReportedAsync()
    {
        await Assert.That(static () => Unusable.Boolean).Throws<InvalidOperationException>();
        await Assert.That(static () => ExpandConverter(null, typeof(bool), new NullConverter<string>(), Unusable.Options, true))
            .Throws<InvalidOperationException>();
    }

    /// <summary>Copies every property through its metadata and compares the result.</summary>
    /// <typeparam name="T">The described type.</typeparam>
    /// <param name="typeInfo">The metadata.</param>
    /// <param name="source">The object to copy.</param>
    /// <param name="copy">Receives the values, if the generated code can write them.</param>
    /// <returns>The asynchronous assertions.</returns>
    private static async Task VerifyMetadataAsync<T>(JsonTypeInfo<T> typeInfo, T source, T copy)
        where T : class
    {
        foreach (var property in typeInfo.Properties)
        {
            var value = property.Get!(source);
#if NET11_0_OR_GREATER
            property.Set!(copy, value);
#else
            // The generator of .NET 10 sets init-only members only while it creates an object.
            await Assert.That(() => property.Set!(copy, value)).Throws<InvalidOperationException>();
#endif
            await Assert.That(property.AttributeProvider).IsNotNull();
        }

        var json = JsonSerializer.Serialize(source, typeInfo);
#if !NET11_0_OR_GREATER
        copy = JsonSerializer.Deserialize(json, typeInfo)!;
#endif
        await Assert.That(JsonSerializer.Serialize(copy, typeInfo)).IsEqualTo(json);
        await Assert.That(typeInfo.ConstructorAttributeProvider).IsNotNull();
    }

    /// <summary>Calls the generated check that a converter supports a type.</summary>
    /// <param name="context">The generated type. The value is not used.</param>
    /// <param name="type">The converted type.</param>
    /// <param name="converter">The converter.</param>
    /// <param name="options">The options.</param>
    /// <param name="validateCanConvert">Whether to check the type.</param>
    /// <returns>The usable converter.</returns>
    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "ExpandConverter")]
    private static extern JsonConverter ExpandConverter(
        QueueStorageJsonContext? context,
        Type type,
        JsonConverter converter,
        JsonSerializerOptions options,
        bool validateCanConvert);

    /// <summary>Writes null for every value.</summary>
    /// <typeparam name="T">The converted type.</typeparam>
    private sealed class NullConverter<T> : JsonConverter<T>
    {
        /// <inheritdoc/>
        public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => default;

        /// <inheritdoc/>
        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteNullValue();
    }

    /// <summary>Claims every type and creates no converter.</summary>
    private sealed class EmptyConverterFactory : JsonConverterFactory
    {
        /// <inheritdoc/>
        public override bool CanConvert(Type typeToConvert) => true;

        /// <inheritdoc/>
        public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options) => null;
    }
}
