// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Serialization;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
#if REACTIVE_SHIM
using CP.Collections.Reactive;
using IoT.Driver.TwinCATRx.Core.Reactive;
using IoT.Driver.TwinCATRx.Reactive;
using MQTTnet.Rx.TwinCAT.Reactive;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
using TwinCatCoreExtensions = IoT.Driver.TwinCATRx.Core.Reactive.TwinCatRxExtensions;
#else
using CP.Collections;
using IoT.Driver.TwinCATRx;
using IoT.Driver.TwinCATRx.Core;
using MQTTnet.Rx.TwinCAT;
using Signal = ReactiveUI.Primitives.Signals.Signal;
using TwinCatCoreExtensions = IoT.Driver.TwinCATRx.Core.TwinCatRxExtensions;
#endif
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the JSON payloads of TwinCAT arrays and structures.</summary>
public sealed partial class TwinCatJsonPayloadTests
{
    /// <summary>The ADS symbol of the structure.</summary>
    private const string Variable = ".Main.Rig";

    /// <summary>The topic of the publications.</summary>
    private const string Topic = "tc/json";

    /// <summary>The structure member.</summary>
    private const string MemberName = "Curve";

    /// <summary>The finite element of the published values.</summary>
    private const double FiniteValue = 1.5;

    /// <summary>A decimal whose JSON text keeps the trailing zero.</summary>
    private const decimal TrailingZero = 1.50M;

    /// <summary>The payload of the published structure.</summary>
    private const string RigPayload = "{\"Pressure\":1.5,\"Limit\":\"Infinity\"}";

    /// <summary>An array that needs no reflection.</summary>
    private static readonly double[] FiniteValues = [FiniteValue];

    /// <summary>The upper bound for asynchronous work.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Native integers, which the JSON serializer does not support.</summary>
    private static readonly nint[] NativeValues = [-1, 1];

    /// <summary>The options that produce the expected JSON.</summary>
    private static readonly JsonSerializerOptions SerializerOptions =
        new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    /// <summary>Verifies observed arrays and structures keep NaN and infinity as named literals.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TagPublish_NotFiniteNumbers_AreNamedLiteralsAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);

        var array = await PublishAsync(
            clients => clients.PublishTcStructMember<double[]>(Topic, MemberName, structure).Subscribe(static _ => { }),
            () => structure[MemberName] = new[] { double.NaN, double.NegativeInfinity, FiniteValue });
        var rig = await PublishAsync(
            clients => clients.PublishTcStructMember<Rig>(Topic, nameof(Rig), structure).Subscribe(static _ => { }),
            () => structure[nameof(Rig)] = new Rig(FiniteValue, double.PositiveInfinity));

        await Assert.That(array).IsEqualTo("[\"NaN\",\"-Infinity\",1.5]");
        await Assert.That(rig).IsEqualTo(RigPayload);
    }

    /// <summary>Verifies structures can be published with generated metadata for standard clients.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PublishWithTypeInfo_StandardClients_UseGeneratedMetadataAsync()
    {
        using var ads = CreateAdsClient();
        IRxTcAdsClient plc = ads;
        var typeInfo = PayloadContext.Default.Rig;

        var tag = await PublishAsync(
            clients => clients.PublishTcPlcTag(Topic, Variable, plc, typeInfo).Subscribe(static _ => { }),
            ads.PublishNotifications);
        var read = await PublishAsync(
            clients => clients.PublishTcPlcRead(Topic, Variable, plc, typeInfo).Subscribe(static _ => { }),
            static () => { });
        var asyncTag = await PublishAsync(
            clients => clients.ToSignal().PublishTcPlcTag(Topic, Variable, plc, typeInfo).ToObservable().Subscribe(static _ => { }),
            ads.PublishNotifications);
        var asyncRead = await PublishAsync(
            clients => clients.ToSignal().PublishTcPlcRead(Topic, Variable, plc, typeInfo).ToObservable().Subscribe(static _ => { }),
            static () => { });

        await Assert.That(tag).IsEqualTo(RigPayload);
        await Assert.That(read).IsEqualTo(RigPayload);
        await Assert.That(asyncTag).IsEqualTo(RigPayload);
        await Assert.That(asyncRead).IsEqualTo(RigPayload);
        await Assert.That(() => Signal.None<IMqttClient>().PublishTcPlcTag<Rig>(Topic, Variable, plc, payloadTypeInfo: null!))
            .Throws<ArgumentNullException>();
    }

    /// <summary>Verifies structures can be published with generated metadata for resilient clients.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PublishWithTypeInfo_ResilientClients_UseGeneratedMetadataAsync()
    {
        using var ads = CreateAdsClient();
        IRxTcAdsClient plc = ads;
        var typeInfo = PayloadContext.Default.Rig;

        var tag = await EnqueueAsync(
            clients => clients.PublishTcPlcTag(Topic, Variable, plc, typeInfo).Subscribe(static _ => { }),
            ads.PublishNotifications);
        var read = await EnqueueAsync(
            clients => clients.PublishTcPlcRead(Topic, Variable, plc, typeInfo).Subscribe(static _ => { }),
            static () => { });
        var asyncTag = await EnqueueAsync(
            clients => clients.ToSignal().PublishTcPlcTag(Topic, Variable, plc, typeInfo).ToObservable().Subscribe(static _ => { }),
            ads.PublishNotifications);
        var asyncRead = await EnqueueAsync(
            clients => clients.ToSignal().PublishTcPlcRead(Topic, Variable, plc, typeInfo).ToObservable().Subscribe(static _ => { }),
            static () => { });

        await Assert.That(tag).IsEqualTo(RigPayload);
        await Assert.That(read).IsEqualTo(RigPayload);
        await Assert.That(asyncTag).IsEqualTo(RigPayload);
        await Assert.That(asyncRead).IsEqualTo(RigPayload);
    }

    /// <summary>Verifies arrays have the same payload as the JSON serializer writes.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Format_Arrays_MatchJsonSerializerAsync()
    {
        var time = new DateTime(2026, 12, 24, 10, 30, 15, 120, DateTimeKind.Utc);
        object[] values =
        [
            new[] { true, false },
            new sbyte[] { sbyte.MinValue, sbyte.MaxValue },
            new byte[] { byte.MinValue, byte.MaxValue },
            new short[] { short.MinValue, short.MaxValue },
            new ushort[] { ushort.MinValue, ushort.MaxValue },
            new[] { int.MinValue, int.MaxValue },
            new[] { uint.MinValue, uint.MaxValue },
            new[] { long.MinValue, long.MaxValue },
            new[] { ulong.MinValue, ulong.MaxValue },
            new[] { float.MinValue, float.Epsilon, float.Pi, float.NaN, float.PositiveInfinity, float.NegativeInfinity },
            new[] { double.MaxValue, double.Epsilon, double.Pi, double.NaN, double.PositiveInfinity, double.NegativeInfinity },
            new[] { decimal.MinValue, TrailingZero },
            new[] { 'a', '"' },
            new[] { "text", "\u00b0<\"", null },
            new[] { time, time.ToLocalTime() },
            new[] { new DateTimeOffset(time), DateTimeOffset.MaxValue },
            new[] { TimeSpan.Zero, TimeSpan.FromMilliseconds(FiniteValue), TimeSpan.MinValue },
            new object?[] { 1, "text", null, new[] { FiniteValue } },
            new[] { new Rig(FiniteValue, double.NaN) },
        ];

        foreach (var value in values)
        {
            var expected = JsonSerializer.Serialize(value, value.GetType(), SerializerOptions);
            await Assert.That(TwinCatPayloadFormatter.Format(value)).IsEqualTo(expected);
        }

        await Assert.That(TwinCatPayloadFormatter.Format<object>(NativeValues)).IsEqualTo("[-1,1]");
        await Assert.That(static () => TwinCatPayloadFormatter.Format<object>(Array.CreateInstance(typeof(double), 1, 1)))
            .Throws<NotSupportedException>();
    }

    /// <summary>Verifies arrays need no reflection while application types do.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    /// <remarks>
    /// The serializer reads its switch once. The test therefore turns the switch off for a separate copy of the bridge and of the
    /// serializer, and reads it first so that the copies of the other tests keep their setting.
    /// </remarks>
    [Test]
    [NotInParallel]
    public async Task StructurePublish_WithoutReflection_ReportsApplicationTypesOnlyAsync()
    {
        const string switchName = "System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault";
        using var structure = new HashTableRx(useUpperCase: false);
        structure[MemberName] = FiniteValues;
        structure[nameof(Rig)] = new Rig(FiniteValue, FiniteValue);
        var errors = new List<Exception>();
        var messages = new List<(string Topic, string Payload)>();
        await Assert.That(JsonSerializer.IsReflectionEnabledByDefault).IsTrue();
        AppContext.SetSwitch(switchName, false);
        try
        {
            using var subscription = ObserveWithSeparateBridge(structure, errors.Add).Subscribe(messages.Add);
        }
        finally
        {
            AppContext.SetSwitch(switchName, true);
        }

        await Assert.That(messages).IsEquivalentTo([($"{Topic}/{MemberName}", "[1.5]")]);
        await Assert.That(errors).Count().IsEqualTo(1);
        await Assert.That(errors[0]).IsTypeOf<NotSupportedException>();
    }

    /// <summary>Observes a structure with a separate copy of the bridge and of the JSON serializer.</summary>
    /// <param name="structure">The structure.</param>
    /// <param name="onError">Receives the reported failures.</param>
    /// <returns>The messages of the bridge copy.</returns>
    private static IObservable<(string Topic, string Payload)> ObserveWithSeparateBridge(HashTableRx structure, Action<Exception> onError)
    {
        var bridge = new IsolatedBridgeContext().LoadFromAssemblyPath(typeof(TwinCatStructureOptions).Assembly.Location);
        var optionsType = bridge.GetType(typeof(TwinCatStructureOptions).FullName!, throwOnError: true)!;
        var options = Activator.CreateInstance(optionsType)!;
        optionsType.GetProperty(nameof(TwinCatStructureOptions.TopicPrefix))!.SetValue(options, Topic);
        optionsType.GetProperty(nameof(TwinCatStructureOptions.ErrorHandler))!.SetValue(options, onError);
        var observe = bridge.GetType(typeof(TwinCatStructureBridgeExtensions).FullName!, throwOnError: true)!
            .GetMethod(nameof(TwinCatStructureBridgeExtensions.ObserveTcStructureMessages))!;
        return (IObservable<(string Topic, string Payload)>)observe.Invoke(null, [structure, options])!;
    }

    /// <summary>Creates a connected simulator with one structure symbol.</summary>
    /// <returns>The connected simulator.</returns>
    private static InMemoryAdsClient CreateAdsClient()
    {
        var ads = new InMemoryAdsClient();
        var settings = new Settings { AdsAddress = "in-memory", SettingsId = "twincat-json" };
        TwinCatCoreExtensions.AddNotification(settings, Variable);
        _ = ads.RegisterSymbol(Variable, new Rig(FiniteValue, double.PositiveInfinity));
        ads.Connect(settings);
        return ads;
    }

    /// <summary>Publishes one value through a standard client.</summary>
    /// <param name="publish">Starts the publication.</param>
    /// <param name="emit">Makes the PLC emit a value.</param>
    /// <returns>The published payload.</returns>
    private static async Task<string> PublishAsync(Func<IObservable<IMqttClient>, IDisposable> publish, Action emit)
    {
        var payload = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = Substitute.For<IMqttClient>();
        _ = client.PublishAsync(Arg.Any<MqttApplicationMessage>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            _ = payload.TrySetResult(call.Arg<MqttApplicationMessage>().ConvertPayloadToString());
            return Task.FromResult(new MqttClientPublishResult(0, MqttClientPublishReasonCode.Success, string.Empty, []));
        });
        using var publication = publish(Signal.Emit(client));
        return await EmitUntilPublishedAsync(payload.Task, emit);
    }

    /// <summary>Publishes one value through a resilient client.</summary>
    /// <param name="publish">Starts the publication.</param>
    /// <param name="emit">Makes the PLC emit a value.</param>
    /// <returns>The enqueued payload.</returns>
    private static async Task<string> EnqueueAsync(Func<IObservable<IResilientMqttClient>, IDisposable> publish, Action emit)
    {
        var payload = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = Substitute.For<IResilientMqttClient>();
        using var processed = new TestSignal<ApplicationMessageProcessedEventArgs>();
        _ = client.ApplicationMessageProcessed.Returns(processed);
        _ = client.EnqueueAsync(Arg.Any<MqttApplicationMessage>()).Returns(call =>
        {
            _ = payload.TrySetResult(call.Arg<MqttApplicationMessage>().ConvertPayloadToString());
            return Task.CompletedTask;
        });
        using var publication = publish(Signal.Emit(client));
        return await EmitUntilPublishedAsync(payload.Task, emit);
    }

    /// <summary>Emits values until one is published, because asynchronous publications subscribe to the PLC later.</summary>
    /// <param name="payload">The published payload.</param>
    /// <param name="emit">Makes the PLC emit a value.</param>
    /// <returns>The first published payload.</returns>
    private static async Task<string> EmitUntilPublishedAsync(Task<string> payload, Action emit)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1));
        do
        {
            emit();
        }
        while (!payload.IsCompleted && await timer.WaitForNextTickAsync(timeout.Token));

        return await payload;
    }

    /// <summary>Describes the JSON payloads of the test structure.</summary>
    [JsonSourceGenerationOptions(NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals)]
    [JsonSerializable(typeof(Rig))]
    private sealed partial class PayloadContext : JsonSerializerContext;

    /// <summary>Loads separate copies of the bridge and of the JSON serializer.</summary>
    private sealed class IsolatedBridgeContext() : AssemblyLoadContext(nameof(IsolatedBridgeContext))
    {
        /// <inheritdoc/>
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var serializer = typeof(JsonSerializer).Assembly;
            return assemblyName.Name == serializer.GetName().Name ? LoadFromAssemblyPath(serializer.Location) : null;
        }
    }

    /// <summary>Provides the members of a published structure.</summary>
    /// <param name="Pressure">The measured pressure.</param>
    /// <param name="Limit">The pressure limit.</param>
    internal sealed record Rig(double Pressure, double Limit);
}
#endif
