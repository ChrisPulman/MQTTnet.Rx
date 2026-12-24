// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
#if REACTIVE_SHIM
using IoT.Driver.ABPlcRx.Reactive;
using MQTTnet.Rx.ABPlc.Reactive;
using BulkPublisher = System.Func<System.IObservable<MQTTnet.IMqttClient>, string, IoT.Driver.ABPlcRx.Reactive.IABPlcRx, string[], System.IObservable<MQTTnet.MqttClientPublishResult>>;
#else
using IoT.Driver.ABPlcRx;
using MQTTnet.Rx.ABPlc;
using BulkPublisher = System.Func<System.IObservable<MQTTnet.IMqttClient>, string, IoT.Driver.ABPlcRx.IABPlcRx, string[], System.IObservable<MQTTnet.MqttClientPublishResult>>;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the payloads that the Allen-Bradley bridges publish.</summary>
public sealed class ABPlcPublishPayloadTests
{
    /// <summary>The MQTT topic that receives the values.</summary>
    private const string Topic = "ab/values";

    /// <summary>The published variable.</summary>
    private const string Variable = "Speed";

    /// <summary>A number whose text depends on the culture.</summary>
    private const double FractionalValue = 1234.5;

    /// <summary>Verifies that single-tag payloads do not depend on the current culture.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TagPayload_UsesInvariantCultureAsync(bool resilient)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        var payload = await PublishTagAsync(resilient, FractionalValue);

        await Assert.That(payload).IsEqualTo("1234.5");
    }

    /// <summary>Verifies that a tag without a value publishes an empty payload.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task MissingTagValue_PublishesEmptyPayloadAsync(bool resilient)
    {
        var payload = await PublishTagAsync<string?>(resilient, null);

        await Assert.That(payload).IsEmpty();
    }

    /// <summary>Verifies that numbers without a JSON representation are published as named literals.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task BulkPayload_WritesNamedFloatingPointLiteralsAsync(bool resilient)
    {
        var payload = await PublishBulkAsync(
            resilient,
            new() { [Variable] = double.NaN, ["Flow"] = new[] { float.PositiveInfinity, float.NegativeInfinity } });

        await Assert.That(payload).IsEqualTo("{\"Speed\":\"NaN\",\"Flow\":[\"Infinity\",\"-Infinity\"]}");
    }

    /// <summary>Verifies that a bulk payload has the same shape as a serialized dictionary.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task BulkPayload_KeepsDictionaryShapeAsync()
    {
        var values = DeviceValues.Create();

        var payload = await PublishBulkAsync(false, values);

        await Assert.That(payload).IsEqualTo(JsonSerializer.Serialize(values));
    }

    /// <summary>Verifies that applications without reflection-based JSON publish the same payload for driver values.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [NotInParallel]
    public async Task BulkPayload_NeedsNoReflectionForDriverValuesAsync()
    {
        var values = DeviceValues.Create();
        _ = values.Remove(DeviceValues.CustomName);
        _ = values.Remove(DeviceValues.CustomArrayName);

        var payload = await ReflectionFreeLibrary.RunAsync(
            typeof(ABPlcBulkMqttExtensions).Assembly,
            library => PublishBulkAsync(false, [values], GetPublisher(library)));

        await Assert.That(payload).IsEqualTo(JsonSerializer.Serialize(values));
    }

    /// <summary>Verifies that a tag value without text publishes an empty payload.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TextlessTagValue_PublishesEmptyPayloadAsync(bool resilient)
    {
        var payload = await PublishTagAsync(resilient, UnusualValues.CreateTextless());

        await Assert.That(payload).IsEmpty();
    }

    /// <summary>Verifies that a snapshot without a JSON form does not end the bridge.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task BulkPayload_ContinuesAfterUnsupportedValueAsync()
    {
        var payload = await PublishBulkAsync(
            false,
            [new() { [Variable] = UnusualValues.CreateGrid() }, new() { [Variable] = FractionalValue }],
            PublishReferenced);

        await Assert.That(payload).IsEqualTo("{\"Speed\":1234.5}");
    }

    /// <summary>Verifies that applications without reflection-based JSON skip values of application types.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [NotInParallel]
    public async Task BulkPayload_SkipsApplicationValuesWithoutReflectionAsync()
    {
        var payload = await ReflectionFreeLibrary.RunAsync(
            typeof(ABPlcBulkMqttExtensions).Assembly,
            static library => PublishBulkAsync(
                false,
                [DeviceValues.Create(), new() { [Variable] = FractionalValue }],
                GetPublisher(library)));

        await Assert.That(payload).IsEqualTo("{\"Speed\":1234.5}");
    }

    /// <summary>Publishes one tag value.</summary>
    /// <typeparam name="T">The tag type.</typeparam>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <param name="value">The tag value.</param>
    /// <returns>The published payload.</returns>
    private static async Task<string> PublishTagAsync<T>(bool resilient, T value)
    {
        using var values = new TestSignal<T?>();
        var plc = Substitute.For<IABPlcRx>();
        _ = plc.Observe(Variable, default(T), Arg.Any<int>()).Returns(values);
        return await BridgePayload.PublishAsync(
            resilient,
            client => client.PublishABPlcTag<T>(Topic, Variable, plc),
            client => client.PublishABPlcTag<T>(Topic, Variable, plc),
            () => values.OnNext(value));
    }

    /// <summary>Gets the bulk publisher of a library copy.</summary>
    /// <param name="library">The library copy.</param>
    /// <returns>The publisher.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static BulkPublisher GetPublisher(Assembly library) =>
        library
            .GetType(typeof(ABPlcBulkMqttExtensions).FullName!, true)!
            .GetMethod(
                nameof(ABPlcBulkMqttExtensions.PublishABPlcTags),
                [typeof(IObservable<IMqttClient>), typeof(string), typeof(IABPlcRx), typeof(string[])])!
            .CreateDelegate<BulkPublisher>();

    /// <summary>Publishes bulk values through the referenced library.</summary>
    /// <param name="client">The client sequence.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="plc">The PLC.</param>
    /// <param name="variables">The variables to observe.</param>
    /// <returns>The publish results.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<MqttClientPublishResult> PublishReferenced(
        IObservable<IMqttClient> client,
        string topic,
        IABPlcRx plc,
        string[] variables) =>
        client.PublishABPlcTags(topic, plc, variables);

    /// <summary>Publishes one bulk snapshot.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <param name="snapshot">The observed values.</param>
    /// <returns>The published payload.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<string> PublishBulkAsync(bool resilient, Dictionary<string, object?> snapshot) =>
        PublishBulkAsync(
            resilient,
            [snapshot],
            PublishReferenced);

    /// <summary>Publishes bulk snapshots.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <param name="snapshots">The observed values in order.</param>
    /// <param name="publish">Publishes through a standard client.</param>
    /// <returns>The published payload.</returns>
    private static async Task<string> PublishBulkAsync(bool resilient, Dictionary<string, object?>[] snapshots, BulkPublisher publish)
    {
        using var values = new TestSignal<IReadOnlyDictionary<string, object?>>();
        var plc = Substitute.For<IABPlcRx>();
        _ = plc.ObserveMany(Variable).Returns(values);
        return await BridgePayload.PublishAsync(
            resilient,
            client => publish(client, Topic, plc, [Variable]),
            client => client.PublishABPlcTags(Topic, plc, Variable),
            () =>
            {
                foreach (var snapshot in snapshots)
                {
                    values.OnNext(snapshot);
                }
            });
    }
}
