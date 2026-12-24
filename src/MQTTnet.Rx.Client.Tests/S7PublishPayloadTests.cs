// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
#if REACTIVE_SHIM
using IoT.Driver.S7PlcRx.Reactive;
using MQTTnet.Rx.S7Plc.Reactive;
using BatchPublisher = System.Func<System.IObservable<MQTTnet.IMqttClient>, string, IoT.Driver.S7PlcRx.Reactive.IRxS7, object?, string[], System.IObservable<MQTTnet.MqttClientPublishResult>>;
#else
using IoT.Driver.S7PlcRx;
using MQTTnet.Rx.S7Plc;
using BatchPublisher = System.Func<System.IObservable<MQTTnet.IMqttClient>, string, IoT.Driver.S7PlcRx.IRxS7, object?, string[], System.IObservable<MQTTnet.MqttClientPublishResult>>;
#endif
using IoT.Driver.Core;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the payloads that the S7 bridges publish.</summary>
public sealed class S7PublishPayloadTests
{
    /// <summary>The MQTT topic that receives the values.</summary>
    private const string Topic = "s7/values";

    /// <summary>The published variable.</summary>
    private const string Variable = "Speed";

    /// <summary>A number whose text depends on the culture.</summary>
    private const double FractionalValue = 1234.5;

    /// <summary>Numbers without a JSON representation.</summary>
    private static readonly float[] InfiniteValues = [float.PositiveInfinity, float.NegativeInfinity];

    /// <summary>Verifies that single-tag payloads do not depend on the current culture.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TagPayload_UsesInvariantCultureAsync(bool resilient)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        using var values = new TestSignal<double>();
        using var plc = Substitute.For<IRxS7>();
        var tag = new LogicalTagKey<double>(Variable);
        _ = plc.Observe(tag).Returns(values);

        var payload = await BridgePayload.PublishAsync(
            resilient,
            client => client.PublishS7PlcTag(Topic, tag, plc),
            client => client.PublishS7PlcTag(Topic, tag, plc),
            () => values.OnNext(FractionalValue));

        await Assert.That(payload).IsEqualTo("1234.5");
    }

    /// <summary>Verifies that numbers without a JSON representation are published as named literals.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task BatchPayload_WritesNamedFloatingPointLiteralsAsync(bool resilient)
    {
        var scalar = await PublishBatchAsync(resilient, Variable, double.NaN);
        var array = await PublishBatchAsync(resilient, Variable, InfiniteValues);

        await Assert.That(scalar).IsEqualTo("{\"Speed\":\"NaN\"}");
        await Assert.That(array).IsEqualTo("{\"Speed\":[\"Infinity\",\"-Infinity\"]}");
    }

    /// <summary>Verifies that a batch payload has the same shape as a serialized dictionary.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task BatchPayload_KeepsDictionaryShapeAsync()
    {
        foreach (var (name, value) in DeviceValues.Create())
        {
            var payload = await PublishBatchAsync(false, name, value);

            await Assert.That(payload).IsEqualTo(JsonSerializer.Serialize(new Dictionary<string, object?> { [name] = value }));
        }
    }

    /// <summary>Verifies that applications without reflection-based JSON publish the same payload for driver values.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [NotInParallel]
    public async Task BatchPayload_NeedsNoReflectionForDriverValuesAsync()
    {
        var values = DeviceValues.Create();
        _ = values.Remove(DeviceValues.CustomName);

        var mismatches = await ReflectionFreeLibrary.RunAsync(
            typeof(S7PlcBulkMqttExtensions).Assembly,
            async library =>
            {
                var publish = GetPublisher(library);
                var different = new List<string>();
                foreach (var (name, value) in values)
                {
                    var payload = await PublishBatchAsync(false, name, value, publish);
                    if (payload != JsonSerializer.Serialize(new Dictionary<string, object?> { [name] = value }))
                    {
                        different.Add($"{name}: {payload}");
                    }
                }

                return different;
            });

        await Assert.That(mismatches).IsEmpty();
    }

    /// <summary>Gets the batch publisher of a library copy.</summary>
    /// <param name="library">The library copy.</param>
    /// <returns>The publisher.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static BatchPublisher GetPublisher(Assembly library) =>
        library
            .GetType(typeof(S7PlcBulkMqttExtensions).FullName!, true)!
            .GetMethod(
                nameof(S7PlcBulkMqttExtensions.PublishS7PlcTags),
                1,
                [typeof(IObservable<IMqttClient>), typeof(string), typeof(IRxS7), Type.MakeGenericMethodParameter(0), typeof(string[])])!
            .MakeGenericMethod(typeof(object))
            .CreateDelegate<BatchPublisher>();

    /// <summary>Publishes one batch snapshot.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <param name="name">The observed variable.</param>
    /// <param name="value">The observed value.</param>
    /// <param name="publish">Publishes through a standard client, or <see langword="null"/> to use the referenced library.</param>
    /// <returns>The published payload.</returns>
    private static async Task<string> PublishBatchAsync<T>(bool resilient, string name, T value, BatchPublisher? publish = null)
    {
        var tag = new Tag(name, "DB1.DBD0", typeof(T)) { Value = value };
        using var values = new TestSignal<Tag?>();
        using var plc = Substitute.For<IRxS7>();
        _ = plc.TagList.Returns([tag]);
        _ = plc.ObserveAll.Returns(values);
        return await BridgePayload.PublishAsync(
            resilient,
            client => publish is null
                ? client.PublishS7PlcTags(Topic, plc, value, name)
                : publish(client, Topic, plc, value, [name]),
            client => client.PublishS7PlcTags(Topic, plc, value, name),
            () => values.OnNext(tag));
    }
}
