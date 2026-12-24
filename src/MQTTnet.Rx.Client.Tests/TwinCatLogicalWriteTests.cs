// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using System.Globalization;
using System.Runtime.CompilerServices;
using IoT.Driver.Core;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using IoT.Driver.TwinCATRx.Reactive;
using MQTTnet.Rx.TwinCAT.Reactive;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using IoT.Driver.TwinCATRx;
using MQTTnet.Rx.TwinCAT;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the order and the error handling of MQTT writes to TwinCAT logical tags.</summary>
public sealed class TwinCatLogicalWriteTests
{
    /// <summary>The bridge topic.</summary>
    private const string Topic = "tc/logical/write";

    /// <summary>A tag name that is not registered.</summary>
    private const string MissingTagName = "Rig.Missing";

    /// <summary>The value written to the first member.</summary>
    private const int FirstValue = 11;

    /// <summary>The value written to the second member.</summary>
    private const int SecondValue = 22;

    /// <summary>The upper bound for asynchronous work.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies two quick writes to members of one structure run one after the other and keep both values.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task QuickWrites_ToOneStructure_KeepBothValuesAsync()
    {
        using var client = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();

        await AssertWritesAreSerializedAsync(
            (tags, topic) => Signal.Emit<IMqttClient>(client).SubscribeTcLogicalTags(topic, tags, ParseAssignment),
            client.SimulateMessageReceivedAsync,
            Topic,
            Topic);
        await AssertWritesAreSerializedAsync(
            (tags, topic) => Signal.Emit<IResilientMqttClient>(resilient).SubscribeTcLogicalTags(topic, tags, ParseAssignment),
            resilient.SimulateMessageReceivedAsync,
            Topic,
            Topic);
    }

    /// <summary>Verifies two bridges that share one logical-tag client do not overwrite each other's members.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task QuickWrites_FromTwoBridges_KeepBothValuesAsync()
    {
        using var client = new MockMqttClient();

        await AssertWritesAreSerializedAsync(
            (tags, topic) => Signal.Emit<IMqttClient>(client).SubscribeTcLogicalTags(topic, tags, ParseAssignment),
            client.SimulateMessageReceivedAsync,
            $"{Topic}/first",
            $"{Topic}/second");
    }

    /// <summary>Verifies invalid payloads and rejected tags are traced and later payloads still reach the PLC.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task FailedWrites_AreTracedAndNextPayloadIsWrittenAsync()
    {
        using var client = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();

        await AssertWriterContinuesAsync(
            (tags, topic) => Signal.Emit<IMqttClient>(client).SubscribeTcLogicalTags(topic, tags, ParseAssignment),
            client.SimulateMessageReceivedAsync,
            $"{Topic}/raw");
        await AssertWriterContinuesAsync(
            (tags, topic) => Signal.Emit<IResilientMqttClient>(resilient).SubscribeTcLogicalTags(topic, tags, ParseAssignment),
            resilient.SimulateMessageReceivedAsync,
            $"{Topic}/resilient");
    }

    /// <summary>Asserts the second write starts only after the PLC confirmed the first one.</summary>
    /// <param name="subscribe">Creates the bridge for a topic.</param>
    /// <param name="send">Delivers one MQTT message.</param>
    /// <param name="firstTopic">The topic of the first write.</param>
    /// <param name="secondTopic">The topic of the second write.</param>
    /// <returns>A task representing the assertions.</returns>
    private static async Task AssertWritesAreSerializedAsync(
        Func<TwinCatLogicalTagClient, string, IDisposable> subscribe,
        Func<string, string, Task> send,
        string firstTopic,
        string secondTopic)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        using var plc = new ManualTwinCatPlc();
        using var tags = plc.CreateLogicalTags();
        using var first = subscribe(tags, firstTopic);
        using var second = firstTopic == secondTopic ? null : subscribe(tags, secondTopic);

        await send(firstTopic, $"{ManualTwinCatPlc.FirstTagName}={ToPayload(FirstValue)}");
        await send(secondTopic, $"{ManualTwinCatPlc.SecondTagName}={ToPayload(SecondValue)}");
        var firstRead = await plc.NextReadAsync(timeout.Token);
        await Assert.That(plc.PendingReads).IsEqualTo(0);
        plc.Answer(firstRead);
        _ = await plc.NextWriteAsync(timeout.Token);
        plc.Answer(await plc.NextReadAsync(timeout.Token));
        _ = await plc.NextWriteAsync(timeout.Token);

        await Assert.That(plc.Value.First).IsEqualTo(FirstValue);
        await Assert.That(plc.Value.Second).IsEqualTo(SecondValue);
    }

    /// <summary>Asserts one writer traces two failures and writes the next payload.</summary>
    /// <param name="subscribe">Creates the bridge for a topic.</param>
    /// <param name="send">Delivers one MQTT message.</param>
    /// <param name="topic">The bridge topic.</param>
    /// <returns>A task representing the assertions.</returns>
    private static async Task AssertWriterContinuesAsync(
        Func<TwinCatLogicalTagClient, string, IDisposable> subscribe,
        Func<string, string, Task> send,
        string topic)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        using var trace = BridgeTraceRecorder.Start();
        using var plc = new ManualTwinCatPlc();
        using var tags = plc.CreateLogicalTags();
        using var bridge = subscribe(tags, topic);

        await send(topic, $"{topic}/invalid");
        await send(topic, $"{MissingTagName}={ToPayload(FirstValue)}");
        await send(topic, $"{ManualTwinCatPlc.FirstTagName}={ToPayload(FirstValue)}");
        plc.Answer(await plc.NextReadAsync(timeout.Token));
        _ = await plc.NextWriteAsync(timeout.Token);

        await Assert.That(plc.Value.First).IsEqualTo(FirstValue);
        await Assert.That(trace.Contains($"{topic}/invalid")).IsTrue();
        await Assert.That(trace.Contains(MissingTagName)).IsTrue();
    }

    /// <summary>Parses a payload of the form <c>tag=number</c>.</summary>
    /// <param name="payload">The payload to parse.</param>
    /// <returns>The value to write.</returns>
    /// <exception cref="FormatException">The payload has another form.</exception>
    private static IReadOnlyCollection<LogicalTagValue> ParseAssignment(string payload)
    {
        var separator = payload.IndexOf('=', StringComparison.Ordinal);
        return separator > 0
            ? [new(payload[..separator], int.Parse(payload[(separator + 1)..], CultureInfo.InvariantCulture), TimeProvider.System.GetUtcNow(), "Good")]
            : throw new FormatException($"Payload '{payload}' is not an assignment.");
    }

    /// <summary>Formats a number as a payload.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The payload.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string ToPayload(int value) => value.ToString(CultureInfo.InvariantCulture);
}
#endif
