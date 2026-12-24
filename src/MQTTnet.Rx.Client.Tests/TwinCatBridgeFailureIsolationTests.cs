// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using System.Globalization;
using System.Runtime.CompilerServices;
using IoT.Driver.Core;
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

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that one failed value never ends a TwinCAT tag bridge.</summary>
public sealed class TwinCatBridgeFailureIsolationTests
{
    /// <summary>The integer ADS symbol.</summary>
    private const string Variable = ".Main.Isolation";

    /// <summary>The ADS symbol that holds text.</summary>
    private const string TextVariable = ".Main.IsolationText";

    /// <summary>The structure member.</summary>
    private const string MemberName = "Value";

    /// <summary>The logical tag of <see cref="Variable"/>.</summary>
    private const string TagName = "Isolation.Value";

    /// <summary>The logical tag of <see cref="TextVariable"/>.</summary>
    private const string TextTagName = "Isolation.Text";

    /// <summary>The number of characters read from <see cref="TextVariable"/>.</summary>
    private const int TextLength = 2;

    /// <summary>The initial symbol value.</summary>
    private const int InitialValue = 1;

    /// <summary>The value written after a failure.</summary>
    private const int NextValue = 42;

    /// <summary>The upper bound for asynchronous work.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies an invalid payload is traced and later payloads still reach the PLC.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ValueWriters_InvalidPayload_IsTracedAndNextPayloadIsWrittenAsync()
    {
        using var raw = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();
        var clients = Signal.Emit<IMqttClient>(raw);
        var resilientClients = Signal.Emit<IResilientMqttClient>(resilient);

        await AssertTagWriterContinuesAsync(
            (topic, plc) => clients.SubscribeTcTag(topic, Variable, plc, ParseInteger),
            raw.SimulateMessageReceivedAsync,
            "tc/isolation/raw/tag");
        await AssertTagWriterContinuesAsync(
            (topic, plc) => clients.SubscribeTcTag(topic, Variable, plc, "id", ParseInteger),
            raw.SimulateMessageReceivedAsync,
            "tc/isolation/raw/id");
        await AssertMemberWriterContinuesAsync(
            (topic, table) => clients.SubscribeTcStructMember(topic, MemberName, table, ParseInteger),
            raw.SimulateMessageReceivedAsync,
            "tc/isolation/raw/member");
        await AssertMemberWriterContinuesAsync(
            (topic, table) => clients.SubscribeTcStructWrite(topic, MemberName, table, ParseInteger),
            raw.SimulateMessageReceivedAsync,
            "tc/isolation/raw/clone");
        await AssertTagWriterContinuesAsync(
            (topic, plc) => resilientClients.SubscribeTcTag(topic, Variable, plc, ParseInteger),
            resilient.SimulateMessageReceivedAsync,
            "tc/isolation/resilient/tag");
        await AssertTagWriterContinuesAsync(
            (topic, plc) => resilientClients.SubscribeTcTag(topic, Variable, plc, "id", ParseInteger),
            resilient.SimulateMessageReceivedAsync,
            "tc/isolation/resilient/id");
        await AssertMemberWriterContinuesAsync(
            (topic, table) => resilientClients.SubscribeTcStructMember(topic, MemberName, table, ParseInteger),
            resilient.SimulateMessageReceivedAsync,
            "tc/isolation/resilient/member");
        await AssertMemberWriterContinuesAsync(
            (topic, table) => resilientClients.SubscribeTcStructWrite(topic, MemberName, table, ParseInteger),
            resilient.SimulateMessageReceivedAsync,
            "tc/isolation/resilient/clone");
    }

    /// <summary>Verifies a hash-table value of another type is traced once and the next value is published.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task HashTablePublish_UnconvertibleValue_IsTracedAndNextValueIsPublishedAsync()
    {
        using var trace = BridgeTraceRecorder.Start();
        using var client = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();
        using var structure = new HashTableRx(useUpperCase: false);
        var results = 0;

        using var tag = Signal.Emit<IMqttClient>(client)
            .PublishTcPlcTag<int>("tc/isolation/hash/tag", MemberName, structure)
            .Subscribe(_ => results++);
        using var member = Signal.Emit<IMqttClient>(client)
            .PublishTcStructMember<int>("tc/isolation/hash/member", MemberName, structure)
            .Subscribe(_ => results++);
        using var resilientTag = Signal.Emit<IResilientMqttClient>(resilient)
            .PublishTcPlcTag<int>("tc/isolation/hash/tag", MemberName, structure)
            .Subscribe(static _ => { });
        using var resilientMember = Signal.Emit<IResilientMqttClient>(resilient)
            .PublishTcStructMember<int>("tc/isolation/hash/member", MemberName, structure)
            .Subscribe(static _ => { });
        structure[MemberName] = "tc-hash-text";
        await trace.WaitForAsync(nameof(InvalidCastException), Timeout);
        structure[MemberName] = NextValue;
        await WaitUntilAsync(() => client.PublishedMessages.Count > 1);

        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo(ToPayload(NextValue));
        await Assert.That(client.PublishedMessages[1].ConvertPayloadToString()).IsEqualTo(ToPayload(NextValue));
        await Assert.That(results).IsEqualTo(client.PublishedMessages.Count);
    }

    /// <summary>Verifies an ADS read of another type is traced and is not repeated.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReadPublish_UnconvertibleValue_IsTracedAndReadOnceAsync()
    {
        using var trace = BridgeTraceRecorder.Start();
        using var client = new MockMqttClient();
        using var ads = CreateAdsClient();
        IRxTcAdsClient plc = ads;
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using var subscription = Signal.Emit<IMqttClient>(client)
            .PublishTcPlcRead<int>("tc/isolation/read", TextVariable, plc)
            .Subscribe(static _ => { }, () => _ = completed.TrySetResult());
        await completed.Task.WaitAsync(Timeout);

        await Assert.That(trace.Contains(nameof(InvalidCastException))).IsTrue();
        await Assert.That(client.PublishedMessages).IsEmpty();
        await Assert.That(ads.OperationMetrics.ReadOperations).IsEqualTo(1);
    }

    /// <summary>Verifies reads without a correlation identifier publish the answer, which carries no identifier.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReadPublish_WithoutCorrelationId_PublishesAnswerAsync()
    {
        using var client = new MockMqttClient();
        using var ads = CreateAdsClient();
        IRxTcAdsClient plc = ads;
        var clients = Signal.Emit<IMqttClient>(client);

        await AssertReadCompletesAsync(clients.PublishTcPlcRead<int>("tc/isolation/read/scalar", Variable, plc));
        await AssertReadCompletesAsync(clients.PublishTcPlcRead<string>("tc/isolation/read/text", TextVariable, TextLength, plc));

        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo("1");
        await Assert.That(client.PublishedMessages[1].ConvertPayloadToString()).IsEqualTo("tc");
    }

    /// <summary>Verifies a read ignores answers to other reads and answers without a value.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReadPublish_IgnoresAnswersOfOtherReadsAsync()
    {
        const string correlationId = "tc-read";
        using var client = new MockMqttClient();
        using var answers = new TestSignal<(string Variable, object? Data, string? Id)>();
        var plc = Substitute.For<IRxTcAdsClient>();
        _ = plc.DataReceived.Returns(answers);

        using var subscription = Signal.Emit<IMqttClient>(client)
            .PublishTcPlcRead<int>("tc/isolation/read/other", Variable, correlationId, plc)
            .Subscribe(static _ => { });
        answers.OnNext((Variable, null, correlationId));
        answers.OnNext((Variable, InitialValue, null));
        answers.OnNext((TextVariable, InitialValue, correlationId));
        answers.OnNext((Variable, NextValue, correlationId));

        plc.Received(1).Read(Variable, correlationId);
        await Assert.That(client.PublishedMessages).Count().IsEqualTo(1);
        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo("42");
    }

    /// <summary>Verifies an ADS notification of another type is traced and the next value is published.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AdsPublish_UnconvertibleValue_IsTracedAndNextValueIsPublishedAsync()
    {
        using var trace = BridgeTraceRecorder.Start();
        using var client = new MockMqttClient();
        using var ads = CreateAdsClient();
        IRxTcAdsClient plc = ads;

        using var subscription = Signal.Emit<IMqttClient>(client)
            .PublishTcPlcTag<int>("tc/isolation/ads", Variable, plc)
            .Subscribe(static _ => { });
        ads.SetValue(Variable, "tc-ads-text");
        ads.SetValue(Variable, NextValue);
        await WaitUntilAsync(() => client.PublishedMessages.Count > 0);

        await Assert.That(trace.Contains(nameof(InvalidCastException))).IsTrue();
        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo(ToPayload(NextValue));
    }

    /// <summary>Verifies a logical-tag value a formatter rejects is traced and later values are published.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LogicalPublish_FormatterFailure_IsTracedAndNextValueIsPublishedAsync()
    {
        const string failure = "tc-logical-format-failure";
        using var trace = BridgeTraceRecorder.Start();
        using var client = new MockMqttClient();
        using var ads = CreateAdsClient();
        using var tags = CreateLogicalTags(ads);
        var clients = Signal.Emit<IMqttClient>(client);

        using var observed = clients
            .PublishTcLogicalTags(
                "tc/isolation/logical",
                [TagName],
                tags,
                static value => Equals(value.Value, NextValue) ? ToPayload(NextValue) : throw new FormatException(failure))
            .Subscribe(static _ => { });
        ads.PublishNotifications();
        ads.SetValue(Variable, NextValue);
        await WaitUntilAsync(() => client.PublishedMessages.Count > 0);
        using var read = clients
            .PublishTcLogicalTagReads(
                "tc/isolation/logical/read",
                [TextTagName, TagName],
                tags,
                static result => result.Value?.Value is int number ? ToPayload(number) : throw new FormatException(failure))
            .Subscribe(static _ => { });
        await WaitUntilAsync(() => client.PublishedMessages.Count > 1);

        await Assert.That(trace.Contains(failure)).IsTrue();
        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo(ToPayload(NextValue));
        await Assert.That(client.PublishedMessages[1].ConvertPayloadToString()).IsEqualTo(ToPayload(NextValue));
    }

    /// <summary>Asserts one ADS writer traces an invalid payload and writes the next one.</summary>
    /// <param name="subscribe">Creates the bridge for a topic.</param>
    /// <param name="send">Delivers one MQTT message.</param>
    /// <param name="topic">The bridge topic.</param>
    /// <returns>A task representing the assertions.</returns>
    private static async Task AssertTagWriterContinuesAsync(
        Func<string, IRxTcAdsClient, IDisposable> subscribe,
        Func<string, string, Task> send,
        string topic)
    {
        using var trace = BridgeTraceRecorder.Start();
        using var ads = CreateAdsClient();
        using var bridge = subscribe(topic, ads);

        await send(topic, $"{topic}/invalid");
        await send(topic, ToPayload(NextValue));

        await Assert.That(ads.TryGetValue<int>(Variable, out var written)).IsTrue();
        await Assert.That(written).IsEqualTo(NextValue);
        await Assert.That(trace.Contains($"{topic}/invalid")).IsTrue();
    }

    /// <summary>Asserts one structure writer traces an invalid payload and writes the next one.</summary>
    /// <param name="subscribe">Creates the bridge for a topic.</param>
    /// <param name="send">Delivers one MQTT message.</param>
    /// <param name="topic">The bridge topic.</param>
    /// <returns>A task representing the assertions.</returns>
    private static async Task AssertMemberWriterContinuesAsync(
        Func<string, HashTableRx, IDisposable> subscribe,
        Func<string, string, Task> send,
        string topic)
    {
        using var trace = BridgeTraceRecorder.Start();
        using var structure = new HashTableRx(useUpperCase: false);
        using var bridge = subscribe(topic, structure);

        await send(topic, $"{topic}/invalid");
        await send(topic, ToPayload(NextValue));

        await Assert.That(structure[MemberName]).IsEqualTo(NextValue);
        await Assert.That(trace.Contains($"{topic}/invalid")).IsTrue();
    }

    /// <summary>Creates a connected simulator with one number and one text symbol.</summary>
    /// <returns>The connected simulator.</returns>
    private static InMemoryAdsClient CreateAdsClient()
    {
        var ads = new InMemoryAdsClient();
        var settings = new Settings { AdsAddress = "in-memory", SettingsId = "twincat-isolation" };
        TwinCatCoreExtensions.AddNotification(settings, Variable);
        TwinCatCoreExtensions.AddWriteVariable(settings, Variable);
        _ = ads.RegisterSymbol(Variable, InitialValue, typeof(object));
        _ = ads.RegisterSymbol(TextVariable, "tc-read-text");
        ads.Connect(settings);
        return ads;
    }

    /// <summary>Subscribes to a read publication and waits until it completes.</summary>
    /// <param name="publication">The read publication.</param>
    /// <returns>A task that completes with the publication.</returns>
    private static async Task AssertReadCompletesAsync(IObservable<MqttClientPublishResult> publication)
    {
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = publication.Subscribe(static _ => { }, () => _ = completed.TrySetResult());
        await completed.Task.WaitAsync(Timeout);
    }

    /// <summary>Creates the logical tags of the simulator symbols.</summary>
    /// <param name="ads">The connected simulator.</param>
    /// <returns>The logical tag client.</returns>
    private static TwinCatLogicalTagClient CreateLogicalTags(InMemoryAdsClient ads)
    {
        var tags = new TwinCatLogicalTagClient(ads);
        _ = tags.CreateTag(TagName, Variable, "Int32");
        _ = tags.CreateTag(TextTagName, TextVariable, "String");
        return tags;
    }

    /// <summary>Parses an integer payload and names a rejected payload in the failure.</summary>
    /// <param name="payload">The payload to parse.</param>
    /// <returns>The parsed number.</returns>
    /// <exception cref="FormatException">The payload is not a number.</exception>
    private static int ParseInteger(string payload) =>
        int.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"Payload '{payload}' is not a number.");

    /// <summary>Formats a number as a payload.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The payload.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string ToPayload(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Waits until a condition is met.</summary>
    /// <param name="condition">The condition to check.</param>
    /// <returns>A task that completes when the condition is met.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1));
        while (!condition())
        {
            _ = await timer.WaitForNextTickAsync(timeout.Token);
        }
    }
}
#endif
