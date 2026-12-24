// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Configuration;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the JSON contract of the saved dashboard layout.</summary>
public sealed class ToolkitJsonContextTests
{
    /// <summary>The upper bound of the saved gauge.</summary>
    private const double GaugeMaximum = 250.5;

    /// <summary>A layout in which no value is the default of its type.</summary>
    private static readonly DashboardTileLayout Layout =
        new("plant/speed", DashboardVisualKind.Gauge, true, "rpm", 1, GaugeMaximum, true, true, MqttQualityOfServiceLevel.ExactlyOnce);

    /// <summary>A context whose options replace the converters of the values.</summary>
    private static readonly ToolkitJsonContext ReplacedValues = new(new()
    {
        Converters =
        {
            new JsonStringEnumConverter<DashboardVisualKind>(),
            new DefaultConverter<MqttQualityOfServiceLevel>(),
            new DefaultConverter<bool>(),
            new DefaultConverter<double>(),
            new DefaultConverter<string>(),
        },
    });

    /// <summary>A context whose options replace the converters of the layouts.</summary>
    private static readonly ToolkitJsonContext ReplacedLayouts = new(new() { Converters = { new DefaultConverter<DashboardTileLayout>(), new DefaultConverter<DashboardTileLayout[]>() } });

    /// <summary>A context whose options contain a factory without converters.</summary>
    private static readonly ToolkitJsonContext Unusable = new(new() { Converters = { new EmptyConverterFactory() } });

    /// <summary>Checks that the file format keeps every value and uses web property names.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LayoutKeepsEveryValueAsync()
    {
        var typeInfo = ToolkitJsonContext.Default.DashboardTileLayoutArray;
        var json = JsonSerializer.Serialize([Layout], typeInfo);
        await Assert.That(json).Contains("\"visualKind\": ");
        await Assert.That(JsonSerializer.Deserialize(json, typeInfo)![0]).IsEqualTo(Layout);
        await Assert.That(JsonSerializer.Serialize(null!, typeInfo)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Deserialize(JsonSerializer.Serialize([null!], typeInfo), typeInfo)![0]).IsNull();
    }

    /// <summary>Checks that the metadata of every property reads, writes and names the matching member.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MetadataMatchesMembersAsync()
    {
        var typeInfo = ToolkitJsonContext.Default.DashboardTileLayout;
        var copy = new DashboardTileLayout(string.Empty, default, false, string.Empty, 0, 0, false, false, default);
        foreach (var property in typeInfo.Properties)
        {
            property.Set!(copy, property.Get!(Layout));
            await Assert.That(property.AttributeProvider).IsNotNull();
        }

        await Assert.That(copy).IsEqualTo(Layout);
        await Assert.That(typeInfo.ConstructorAttributeProvider).IsNotNull();
    }

    /// <summary>Checks which types the context describes.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ContextDescribesOnlyLayoutTypesAsync()
    {
        var context = new ToolkitJsonContext();
        JsonTypeInfo[] described =
        [
            context.Boolean,
            context.Double,
            context.String,
            context.DashboardVisualKind,
            context.MqttQualityOfServiceLevel,
            context.DashboardTileLayout,
            context.DashboardTileLayoutArray,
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
        var json = JsonSerializer.Serialize(Layout, ReplacedValues.DashboardTileLayout);
        await Assert.That(json).Contains("\"VisualKind\":\"Gauge\"");
        await Assert.That(json).Contains("\"Topic\":null");
        await Assert.That(JsonSerializer.Serialize(Layout, ReplacedLayouts.DashboardTileLayout)).IsEqualTo("null");
        await Assert.That(JsonSerializer.Serialize([Layout], ReplacedLayouts.DashboardTileLayoutArray)).IsEqualTo("null");
    }

    /// <summary>Checks that unusable converters are reported.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnusableConvertersAreReportedAsync()
    {
        await Assert.That(static () => Unusable.Boolean).Throws<InvalidOperationException>();
        await Assert.That(static () => ExpandConverter(null, typeof(bool), new DefaultConverter<string>(), Unusable.Options, true))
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
        ToolkitJsonContext? context,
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
