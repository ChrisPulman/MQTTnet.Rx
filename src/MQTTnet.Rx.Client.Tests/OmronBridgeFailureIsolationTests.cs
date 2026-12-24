// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using IoT.Driver.Core;
#if REACTIVE_SHIM
using IoT.Driver.OmronPlcRx.Reactive;
using IoT.Driver.OmronPlcRx.Reactive.Tags;
using MQTTnet.Rx.OmronPlc.Reactive;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using IoT.Driver.OmronPlcRx;
using IoT.Driver.OmronPlcRx.Tags;
using MQTTnet.Rx.OmronPlc;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that one failed payload or PLC write never ends an Omron bridge.</summary>
public sealed class OmronBridgeFailureIsolationTests
{
    /// <summary>The topic used by the bridges.</summary>
    private const string Topic = "omron/isolation";

    /// <summary>The first registered tag name.</summary>
    private const string TagName = "Isolation.First";

    /// <summary>The second registered tag name.</summary>
    private const string SecondTagName = "Isolation.Second";

    /// <summary>A tag name that is not registered.</summary>
    private const string MissingTagName = "Isolation.Missing";

    /// <summary>A payload no parser accepts.</summary>
    private const string BadPayload = "not-a-number";

    /// <summary>The first written value.</summary>
    private const int FirstValue = 11;

    /// <summary>The second written value.</summary>
    private const int SecondValue = 12;

    /// <summary>The third written value.</summary>
    private const int ThirdValue = 13;

    /// <summary>The number of failures caused by one rejected write and one invalid payload.</summary>
    private const int ExpectedOrderedErrors = 2;

    /// <summary>The number of rejected values in two bulk payloads.</summary>
    private const int ExpectedBulkErrors = 2;

    /// <summary>The upper bound for asynchronous work.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The typed key of the first tag.</summary>
    private static readonly LogicalTagKey<int> Tag = new(TagName);

    /// <summary>Verifies an invalid payload is traced and later payloads still reach the PLC.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTag_InvalidPayload_IsTracedAndNextPayloadIsWrittenAsync()
    {
        const string payload = "omron-single-invalid-payload";
        using var trace = BridgeTraceRecorder.Start();
        using var simulator = CreateSimulator();
        using var client = new MockMqttClient();
        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeOmronPlcTag(Topic, Tag, simulator, ParseInteger);

        await client.SimulateMessageReceivedAsync(Topic, payload);
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(FirstValue));

        await Assert.That(simulator.GetValue(Tag)).IsEqualTo(FirstValue);
        await Assert.That(trace.Contains(payload)).IsTrue();
    }

    /// <summary>Verifies a failed PLC write is traced and later payloads still reach the PLC.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTag_FailedWrite_IsTracedAndNextPayloadIsWrittenAsync()
    {
        const string failure = "omron-single-write-failure";
        using var trace = BridgeTraceRecorder.Start();
        using var simulator = CreateSimulator();
        using var client = new MockMqttClient();
        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeOmronPlcTag(Topic, Tag, simulator, ParseInteger);

        simulator.QueueFault(OmronSimulatorOperation.Write, new InvalidOperationException(failure), 1, false);
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(FirstValue));
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(SecondValue));

        await Assert.That(simulator.GetValue(Tag)).IsEqualTo(SecondValue);
        await Assert.That(trace.Contains(failure)).IsTrue();
    }

    /// <summary>Verifies every client sequence reports conversion and write failures to the callback and continues.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTag_WithCallback_ReportsFailuresForEveryClientSequenceAsync()
    {
        using var raw = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();

        await AssertSingleTagReportsAsync(
            (topic, plc, onError) => Signal.Emit<IMqttClient>(raw).SubscribeOmronPlcTag(topic, Tag, plc, ParseInteger, onError),
            raw.SimulateMessageReceivedAsync,
            $"{Topic}/raw");
        await AssertSingleTagReportsAsync(
            (topic, plc, onError) => Signal.Emit<IResilientMqttClient>(resilient).SubscribeOmronPlcTag(topic, Tag, plc, ParseInteger, onError),
            resilient.SimulateMessageReceivedAsync,
            $"{Topic}/resilient");
        await AssertSingleTagReportsAsync(
            (topic, plc, onError) => SignalAsync.Return<IMqttClient>(raw).SubscribeOmronPlcTag(topic, Tag, plc, ParseInteger, onError),
            raw.SimulateMessageReceivedAsync,
            $"{Topic}/async/raw");
        await AssertSingleTagReportsAsync(
            (topic, plc, onError) => SignalAsync.Return<IResilientMqttClient>(resilient).SubscribeOmronPlcTag(topic, Tag, plc, ParseInteger, onError),
            resilient.SimulateMessageReceivedAsync,
            $"{Topic}/async/resilient");
    }

    /// <summary>Verifies the callback overloads reject missing arguments.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTag_WithCallback_ValidatesArgumentsAsync()
    {
        using var simulator = CreateSimulator();
        var clients = Signal.None<IMqttClient>();
        var resilientClients = Signal.None<IResilientMqttClient>();
        IObservableAsync<IMqttClient> missingClients = null!;
        IObservableAsync<IResilientMqttClient> missingResilientClients = null!;

        await Assert.That(() => clients.SubscribeOmronPlcTag(Topic, Tag, simulator, null!, static _ => { }))
            .Throws<ArgumentNullException>();
        await Assert.That(() => resilientClients.SubscribeOmronPlcTag(" ", Tag, simulator, ParseInteger, static _ => { }))
            .Throws<ArgumentException>();
        await Assert.That(() => missingClients.SubscribeOmronPlcTag(Topic, Tag, simulator, ParseInteger, static _ => { }))
            .Throws<ArgumentNullException>();
        await Assert.That(() => missingResilientClients.SubscribeOmronPlcTag(Topic, Tag, simulator, ParseInteger, static _ => { }))
            .Throws<ArgumentNullException>();
    }

    /// <summary>Verifies ordered writes continue in receive order after a parser and a PLC failure.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OrderedTag_Failures_AreReportedAndLaterPayloadsKeepOrderAsync()
    {
        using var simulator = CreateSimulator();
        using var client = new MockMqttClient();
        var errors = new ConcurrentQueue<Exception>();

        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeOmronPlcTagOrdered(
            Topic,
            Tag,
            simulator,
            ParseInteger,
            errors.Enqueue,
            CancellationToken.None);

        simulator.QueueFault(OmronSimulatorOperation.Write, new InvalidOperationException("The PLC rejected the write."), 1, false);
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(FirstValue));
        await client.SimulateMessageReceivedAsync(Topic, BadPayload);
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(SecondValue));
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(ThirdValue));
        await WaitUntilAsync(() => SuccessfulWrites(simulator).Contains(ThirdValue));

        await Assert.That(SuccessfulWrites(simulator)).IsEquivalentTo([SecondValue, ThirdValue]);
        await Assert.That(errors.Count).IsEqualTo(ExpectedOrderedErrors);
        await Assert.That(errors.TryDequeue(out var writeError) && writeError is OmronPLCException).IsTrue();
        await Assert.That(errors.TryDequeue(out var parseError) && parseError is FormatException).IsTrue();
    }

    /// <summary>Verifies an ordered write survives a throwing error callback.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OrderedTag_ThrowingCallback_IsTracedAndBridgeContinuesAsync()
    {
        const string failure = "omron-ordered-callback-failure";
        using var trace = BridgeTraceRecorder.Start();
        using var simulator = CreateSimulator();
        using var client = new MockMqttClient();

        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeOmronPlcTagOrdered(
            Topic,
            Tag,
            simulator,
            ParseInteger,
            static _ => throw new InvalidOperationException(failure),
            CancellationToken.None);

        await client.SimulateMessageReceivedAsync(Topic, BadPayload);
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(FirstValue));
        await WaitUntilAsync(() => SuccessfulWrites(simulator).Contains(FirstValue));
        await trace.WaitForAsync(failure, Timeout);

        await Assert.That(SuccessfulWrites(simulator)).IsEquivalentTo([FirstValue]);
    }

    /// <summary>Verifies every rejected value of a bulk write is reported with its tag name.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BulkTags_RejectedValues_AreReportedWithTagNamesAsync()
    {
        using var simulator = CreateSimulator();
        using var logicalTags = CreateLogicalTags(simulator);
        using var client = new MockMqttClient();
        var errors = new ConcurrentQueue<Exception>();

        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeOmronLogicalTags(
            Topic,
            logicalTags,
            static payload =>
            [
                new(MissingTagName, FirstValue, DateTimeOffset.UnixEpoch),
                new(TagName, ParseInteger(payload), DateTimeOffset.UnixEpoch),
            ],
            errors.Enqueue,
            CancellationToken.None);

        await client.SimulateMessageReceivedAsync(Topic, ToPayload(FirstValue));
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(SecondValue));
        await WaitUntilAsync(() => SuccessfulWrites(simulator).Contains(SecondValue) && errors.Count >= ExpectedBulkErrors);

        await Assert.That(errors.Count).IsEqualTo(ExpectedBulkErrors);
        await Assert.That(errors.TryPeek(out var error) && error.Message.Contains(MissingTagName, StringComparison.Ordinal)).IsTrue();
        await Assert.That(SuccessfulWrites(simulator)).IsEquivalentTo([FirstValue, SecondValue]);
    }

    /// <summary>Verifies bulk write failures are traced when no callback was supplied.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BulkTags_WithoutCallback_TracesFailuresAsync()
    {
        const string failure = "omron-bulk-parser-failure";
        using var trace = BridgeTraceRecorder.Start();
        using var simulator = CreateSimulator();
        using var logicalTags = CreateLogicalTags(simulator);
        using var client = new MockMqttClient();
        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeOmronLogicalTags(
            Topic,
            logicalTags,
            static _ => throw new FormatException(failure),
            CancellationToken.None);

        await client.SimulateMessageReceivedAsync(Topic, BadPayload);

        await trace.WaitForAsync(failure, Timeout);
        await Assert.That(client.ApplicationMessageHandlerCount).IsEqualTo(1);
    }

    /// <summary>Verifies a value the payload formatter rejects is traced and later values are published.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BulkPublish_FormatterFailure_IsTracedAndNextValueIsPublishedAsync()
    {
        const string failure = "omron-bulk-formatter-failure";
        using var trace = BridgeTraceRecorder.Start();
        using var simulator = CreateSimulator();
        using var logicalTags = CreateLogicalTags(simulator);
        using var client = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();
        var formatted = 0;
        string Format(LogicalTagValue value) => value.Value is FirstValue
            ? ToPayload(Interlocked.Increment(ref formatted))
            : throw new FormatException(failure);

        using var subscription = await Task.Run(() => Signal.Emit<IMqttClient>(client)
            .PublishOmronLogicalTags(Topic, logicalTags, Format, TagName)
            .Subscribe(static _ => { })).WaitAsync(Timeout);
        using var resilientSubscription = await Task.Run(() => Signal.Emit<IResilientMqttClient>(resilient)
            .PublishOmronLogicalTags(Topic, logicalTags, Format, TagName)
            .Subscribe(static _ => { })).WaitAsync(Timeout);
        await simulator.WriteValueAsync(Tag, FirstValue, CancellationToken.None);
        await WaitUntilAsync(() => client.PublishedMessages.Count > 0 && Volatile.Read(ref formatted) > 1);
        await trace.WaitForAsync(failure, Timeout);

        await Assert.That(client.PublishedMessages.Count).IsEqualTo(1);
    }

    /// <summary>Verifies a tag value that does not fit the requested type is traced and later values are published.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTagPublish_UnconvertibleValue_IsTracedAndNextValueIsPublishedAsync()
    {
        const string textTagName = "Isolation.Text";
        using var trace = BridgeTraceRecorder.Start();
        using var simulator = CreateSimulator();
        simulator.Seed(new(textTagName, "D412[4]"), BadPayload);
        using var client = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();
        var tag = new LogicalTagKey<int>(textTagName);

        using var subscription = await Task.Run(() => Signal.Emit<IMqttClient>(client)
            .PublishOmronPlcTag(Topic, tag, simulator)
            .Subscribe(static _ => { })).WaitAsync(Timeout);
        using var resilientSubscription = await Task.Run(() => Signal.Emit<IResilientMqttClient>(resilient)
            .PublishOmronPlcTag(Topic, tag, simulator)
            .Subscribe(static _ => { })).WaitAsync(Timeout);
        await simulator.WriteValueAsync(new(textTagName), ToPayload(SecondValue), CancellationToken.None);
        await WaitUntilAsync(() => client.PublishedMessages.Count > 0);

        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo(ToPayload(SecondValue));
        await Assert.That(trace.Contains("Omron tag value could not be formatted")).IsTrue();
    }

    /// <summary>Verifies a tag that was not read yet is published with the default value of its type.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTagPublish_UnreadTag_PublishesDefaultValueAsync()
    {
        const string unreadTagName = "Isolation.Unread";
        using var simulator = CreateSimulator();
        simulator.AddUpdateTagItem<int>(new(unreadTagName, "D416"));
        using var client = new MockMqttClient();

        using var subscription = Signal.Emit<IMqttClient>(client)
            .PublishOmronPlcTag(Topic, new LogicalTagKey<int>(unreadTagName), simulator)
            .Subscribe(static _ => { });
        await WaitUntilAsync(() => client.PublishedMessages.Count > 0);

        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo("0");
    }

    /// <summary>Asserts one single-tag bridge reports two failures and then writes the next payload.</summary>
    /// <param name="subscribe">Starts the bridge with a topic, a PLC, and an error callback.</param>
    /// <param name="send">Simulates one received message.</param>
    /// <param name="topic">The topic of this bridge.</param>
    /// <returns>A task representing the assertions.</returns>
    private static async Task AssertSingleTagReportsAsync(
        Func<string, IOmronPlcRx, Action<Exception>, IDisposable> subscribe,
        Func<string, string, Task> send,
        string topic)
    {
        using var simulator = CreateSimulator();
        var errors = new List<Exception>();
        using var subscription = subscribe(topic, simulator, errors.Add);

        await send(topic, BadPayload);
        simulator.QueueFault(OmronSimulatorOperation.Write, new InvalidOperationException("The PLC rejected the write."), 1, false);
        await send(topic, ToPayload(FirstValue));
        await send(topic, ToPayload(SecondValue));

        await Assert.That(errors.Count).IsEqualTo(ExpectedOrderedErrors);
        await Assert.That(errors[0]).IsTypeOf<FormatException>();
        await Assert.That(errors[1]).IsTypeOf<OmronPLCException>();
        await Assert.That(SuccessfulWrites(simulator)).IsEquivalentTo([SecondValue]);
    }

    /// <summary>Formats a value as an MQTT payload.</summary>
    /// <param name="value">The value to format.</param>
    /// <returns>The invariant payload.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string ToPayload(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Parses an integer and names the rejected payload in the failure.</summary>
    /// <param name="payload">The MQTT payload.</param>
    /// <returns>The parsed value.</returns>
    /// <exception cref="FormatException">Thrown when the payload is not an integer.</exception>
    private static int ParseInteger(string payload) =>
        int.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"The payload '{payload}' is not an integer.");

    /// <summary>Creates a simulator with both tags registered.</summary>
    /// <returns>The configured simulator.</returns>
    private static OmronPlcSimulator CreateSimulator()
    {
        var simulator = new OmronPlcSimulator();
        simulator.Seed(new(TagName, "D410"), 0);
        simulator.Seed(new(SecondTagName, "D411"), 0);
        return simulator;
    }

    /// <summary>Creates a logical-tag client over the simulator.</summary>
    /// <param name="simulator">The simulator.</param>
    /// <returns>The logical-tag client.</returns>
    private static OmronLogicalTagClient CreateLogicalTags(OmronPlcSimulator simulator)
    {
        var logicalTags = new OmronLogicalTagClient(simulator);
        _ = logicalTags.CreateTag<int>(new(TagName, "D410"));
        _ = logicalTags.CreateTag<int>(new(SecondTagName, "D411"));
        return logicalTags;
    }

    /// <summary>Gets the values the simulator accepted, in write order.</summary>
    /// <param name="simulator">The simulator.</param>
    /// <returns>The written values.</returns>
    private static List<int> SuccessfulWrites(OmronPlcSimulator simulator)
    {
        var values = new List<int>();
        foreach (var operation in simulator.Operations)
        {
            if (operation is { Operation: OmronSimulatorOperation.Write, Succeeded: true, Value: int value })
            {
                values.Add(value);
            }
        }

        return values;
    }

    /// <summary>Waits until a condition becomes true.</summary>
    /// <param name="condition">The awaited condition.</param>
    /// <returns>A task representing the wait.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var cancellation = new CancellationTokenSource(Timeout);
        while (!condition())
        {
            cancellation.Token.ThrowIfCancellationRequested();
            await Task.Yield();
        }
    }
}
