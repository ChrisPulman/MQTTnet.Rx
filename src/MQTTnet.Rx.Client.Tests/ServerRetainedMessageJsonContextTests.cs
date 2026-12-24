// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using MQTTnet.Packets;
using MQTTnet.Protocol;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the JSON contract of the retained-message file.</summary>
public sealed class ServerRetainedMessageJsonContextTests
{
    /// <summary>A message in which no value is the default of its type.</summary>
    private static readonly MqttRetainedMessageModel Message = new()
    {
        ContentType = "text/plain",
        CorrelationData = [4, 5],
        MessageExpiryInterval = 60,
        Payload = [1, 2, 3],
        PayloadFormatIndicator = MqttPayloadFormatIndicator.CharacterData,
        QualityOfServiceLevel = MqttQualityOfServiceLevel.ExactlyOnce,
        ResponseTopic = "retained/response",
        Topic = "retained/topic",
        UserProperties = [new("site", new ReadOnlyMemory<byte>([6, 7]))],
    };

    /// <summary>A context whose options replace the converters of the values.</summary>
    private static readonly MqttRetainedMessageJsonContext ReplacedValues = new(new()
    {
        Converters =
        {
            new JsonStringEnumConverter<MqttPayloadFormatIndicator>(),
            new DefaultConverter<MqttQualityOfServiceLevel>(),
            new DefaultConverter<uint>(),
            new DefaultConverter<string>(),
            new DefaultConverter<byte[]>(),
            new DefaultConverter<List<MqttUserProperty>>(),
            new DefaultConverter<MqttUserProperty>(),
            new DefaultConverter<ReadOnlyMemory<byte>>(),
        },
    });

    /// <summary>A context whose options replace the converters of the messages.</summary>
    private static readonly MqttRetainedMessageJsonContext ReplacedMessages = new(new()
    {
        Converters = { new DefaultConverter<MqttRetainedMessageModel>(), new DefaultConverter<List<MqttRetainedMessageModel>>() },
    });

    /// <summary>A context whose options contain a factory without converters.</summary>
    private static readonly MqttRetainedMessageJsonContext Unusable = new(new() { Converters = { new EmptyConverterFactory() } });

    /// <summary>Checks that the file format keeps every value of a message.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MessageKeepsEveryValueAsync()
    {
        var typeInfo = MqttRetainedMessageJsonContext.Default.ListMqttRetainedMessageModel;
        var json = JsonSerializer.Serialize([Message], typeInfo);
        var copy = JsonSerializer.Deserialize(json, typeInfo)![0];
        await Assert.That(JsonSerializer.Serialize([copy], typeInfo)).IsEqualTo(json);
        await Assert.That(json).Contains("\"UserProperties\":[{\"Name\":\"site\",\"ValueBuffer\":\"Bgc=\"}]");
        await Assert.That(JsonSerializer.Serialize(null!, typeInfo)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Deserialize(JsonSerializer.Serialize([null!], typeInfo), typeInfo)![0]).IsNull();
    }

    /// <summary>Checks that the metadata of every property names and reads the matching member.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MetadataMatchesMembersAsync()
    {
        var typeInfo = MqttRetainedMessageJsonContext.Default.MqttRetainedMessageModel;
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in typeInfo.Properties)
        {
            values[property.Name] = property.Get!(Message);
            await Assert.That(property.AttributeProvider).IsNotNull();
#if !NET11_0_OR_GREATER
            if (property.Name is nameof(Message.CorrelationData) or nameof(Message.Payload) or nameof(Message.UserProperties))
            {
                // The generator of .NET 10 sets init-only members only while it creates an object.
                await Assert.That(() => property.Set!(new MqttRetainedMessageModel(), null)).Throws<InvalidOperationException>();
            }
#endif
        }

        await Assert.That(values).IsEquivalentTo(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [nameof(Message.ContentType)] = Message.ContentType,
            [nameof(Message.CorrelationData)] = Message.CorrelationData,
            [nameof(Message.MessageExpiryInterval)] = Message.MessageExpiryInterval,
            [nameof(Message.Payload)] = Message.Payload,
            [nameof(Message.PayloadFormatIndicator)] = Message.PayloadFormatIndicator,
            [nameof(Message.QualityOfServiceLevel)] = Message.QualityOfServiceLevel,
            [nameof(Message.ResponseTopic)] = Message.ResponseTopic,
            [nameof(Message.Topic)] = Message.Topic,
            [nameof(Message.UserProperties)] = Message.UserProperties,
        });
        await Assert.That(typeInfo.ConstructorAttributeProvider).IsNotNull();
    }

    /// <summary>Checks that the metadata of the user properties reads the matching members.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UserPropertyMetadataMatchesMembersAsync()
    {
        var context = MqttRetainedMessageJsonContext.Default;
        var userProperty = Message.UserProperties![0];
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in context.MqttUserProperty.Properties)
        {
            values[property.Name] = property.Get!(userProperty);
            await Assert.That(property.AttributeProvider).IsNotNull();
        }

        await Assert.That(values[nameof(MqttUserProperty.Name)]).IsEqualTo(userProperty.Name);
        await Assert.That(values[nameof(MqttUserProperty.ValueBuffer)]).IsEqualTo(userProperty.ValueBuffer);
        await Assert.That((List<MqttUserProperty>)context.ListMqttUserProperty.CreateObject!()).IsEmpty();
    }

    /// <summary>Checks which types the context describes.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ContextDescribesOnlyMessageTypesAsync()
    {
        var context = new MqttRetainedMessageJsonContext();
        JsonTypeInfo[] described =
        [
            context.ByteArray,
            context.ReadOnlyMemoryByte,
            context.UInt32,
            context.String,
            context.MqttPayloadFormatIndicator,
            context.MqttQualityOfServiceLevel,
            context.MqttUserProperty,
            context.ListMqttUserProperty,
            context.MqttRetainedMessageModel,
            context.ListMqttRetainedMessageModel,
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
        var json = JsonSerializer.Serialize(Message, ReplacedValues.MqttRetainedMessageModel);
        await Assert.That(json).Contains("\"PayloadFormatIndicator\":\"CharacterData\"");
        await Assert.That(json).Contains("\"Payload\":null");
        await Assert.That(json).Contains("\"MessageExpiryInterval\":null");
        await Assert.That(JsonSerializer.Serialize(Message, ReplacedMessages.MqttRetainedMessageModel)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Serialize([Message], ReplacedMessages.ListMqttRetainedMessageModel)).IsEqualTo("null");
    }

    /// <summary>Checks that unusable converters are reported.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnusableConvertersAreReportedAsync()
    {
        await Assert.That(static () => Unusable.UInt32).Throws<InvalidOperationException>();
        await Assert.That(static () => ExpandConverter(null, typeof(uint), new DefaultConverter<string>(), Unusable.Options, true))
            .Throws<InvalidOperationException>();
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
        MqttRetainedMessageJsonContext? context,
        Type type,
        JsonConverter converter,
        JsonSerializerOptions options,
        bool validateCanConvert);

    /// <summary>Writes null for every value.</summary>
    /// <typeparam name="T">The converted type.</typeparam>
    private sealed class DefaultConverter<T> : JsonConverter<T>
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
