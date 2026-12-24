// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using IoT.Driver.Core;
#if REACTIVE_SHIM
using IoT.Driver.MitsubishiRx.Reactive;
using MQTTnet.Rx.Mitsubishi.Reactive;
using MitsubishiClient = IoT.Driver.MitsubishiRx.Reactive.MitsubishiRx;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using IoT.Driver.MitsubishiRx;
using MQTTnet.Rx.Mitsubishi;
using MitsubishiClient = IoT.Driver.MitsubishiRx.MitsubishiRx;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that one failed payload, PLC read, or PLC write never ends or hides a Mitsubishi bridge failure.</summary>
public sealed class MitsubishiBridgeFailureIsolationTests
{
    /// <summary>The topic used by the bridges.</summary>
    private const string Topic = "mitsubishi/isolation";

    /// <summary>The writable tag name.</summary>
    private const string TagName = "Isolation.Value";

    /// <summary>The writable device address.</summary>
    private const string Address = "D500";

    /// <summary>The read-only tag name.</summary>
    private const string ReadOnlyTagName = "Isolation.ReadOnly";

    /// <summary>The read-only device address.</summary>
    private const string ReadOnlyAddress = "D501";

    /// <summary>The first written value.</summary>
    private const ushort FirstValue = 21;

    /// <summary>The second written value.</summary>
    private const ushort SecondValue = 22;

    /// <summary>The port stored in the simulator options.</summary>
    private const int SimulatorPort = 49_998;

    /// <summary>The tag polling interval.</summary>
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMilliseconds(20);

    /// <summary>The upper bound for asynchronous work.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The typed key of the writable tag.</summary>
    private static readonly LogicalTagKey<ushort> Tag = new(TagName);

    /// <summary>Verifies failures are traced without a callback and the next payload is written.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTag_WithoutCallback_TracesFailuresAndContinuesAsync()
    {
        const string invalidPayload = "mitsubishi-single-invalid-payload";
        using var trace = BridgeTraceRecorder.Start();
        await using var fixture = CreateFixture();
        using var client = new MockMqttClient();
        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeMitsubishiTag(
            Topic,
            Tag,
            fixture.LogicalTags,
            ParseValue,
            null,
            CancellationToken.None);

        await client.SimulateMessageReceivedAsync(Topic, invalidPayload);
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(FirstValue));
        await WaitUntilAsync(() => fixture.Memory.ReadWord(Address) == FirstValue);

        await trace.WaitForAsync(invalidPayload, Timeout);
    }

    /// <summary>Verifies a rejected single-tag write is traced without a callback.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTag_RejectedWriteWithoutCallback_IsTracedAsync()
    {
        using var trace = BridgeTraceRecorder.Start();
        await using var fixture = CreateFixture();
        using var client = new MockMqttClient();
        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeMitsubishiTag(
            Topic,
            new(ReadOnlyTagName),
            fixture.LogicalTags,
            ParseValue,
            null,
            CancellationToken.None);

        await client.SimulateMessageReceivedAsync(Topic, ToPayload(FirstValue));

        await trace.WaitForAsync(ReadOnlyTagName, Timeout);
        await Assert.That(fixture.Memory.ReadWord(ReadOnlyAddress)).IsEqualTo((ushort)0);
    }

    /// <summary>Verifies bulk failures are traced without a callback and the next payload is written.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BulkTags_WithoutCallback_TracesFailuresAndContinuesAsync()
    {
        const string invalidPayload = "mitsubishi-bulk-invalid-payload";
        using var trace = BridgeTraceRecorder.Start();
        await using var fixture = CreateFixture();
        using var client = new MockMqttClient();
        using var subscription = Signal.Emit<IMqttClient>(client).SubscribeMitsubishiTags(
            Topic,
            fixture.LogicalTags,
            static payload => [new(TagName, ParseValue(payload), DateTimeOffset.UnixEpoch)],
            null,
            CancellationToken.None);

        await client.SimulateMessageReceivedAsync(Topic, invalidPayload);
        await client.SimulateMessageReceivedAsync(Topic, ToPayload(SecondValue));
        await WaitUntilAsync(() => fixture.Memory.ReadWord(Address) == SecondValue);

        await trace.WaitForAsync(invalidPayload, Timeout);
    }

    /// <summary>Verifies a failed PLC read is traced and later values are published.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SingleTagPublish_FailedRead_IsTracedAndNextValueIsPublishedAsync()
    {
        using var trace = BridgeTraceRecorder.Start();
        await using var fixture = CreateFixture();
        using var client = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();
        fixture.Memory.WriteWord(Address, FirstValue);
        fixture.RejectNextRead();

        using var subscription = Signal.Emit<IMqttClient>(client)
            .PublishMitsubishiTag(Topic, Tag, fixture.LogicalTags, ToPayload)
            .Subscribe(static _ => { });
        using var resilientSubscription = Signal.Emit<IResilientMqttClient>(resilient)
            .PublishMitsubishiTag(Topic, Tag, fixture.LogicalTags, ToPayload)
            .Subscribe(static _ => { });
        await WaitUntilAsync(() => client.PublishedMessages.Count > 0);

        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo(ToPayload(FirstValue));
        await trace.WaitForAsync($"'{TagName}'", Timeout);
    }

    /// <summary>Verifies failed PLC reads are traced instead of being published as empty payloads.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BulkPublish_FailedRead_IsTracedAndNotPublishedAsync()
    {
        using var trace = BridgeTraceRecorder.Start();
        await using var fixture = CreateFixture();
        using var client = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();
        fixture.Memory.WriteWord(ReadOnlyAddress, FirstValue);
        fixture.RejectNextRead();

        using var subscription = Signal.Emit<IMqttClient>(client)
            .PublishMitsubishiTags(Topic, fixture.LogicalTags, ReadOnlyTagName)
            .Subscribe(static _ => { });
        using var resilientSubscription = Signal.Emit<IResilientMqttClient>(resilient)
            .PublishMitsubishiTags(Topic, fixture.LogicalTags, ReadOnlyTagName)
            .Subscribe(static _ => { });
        await WaitUntilAsync(() => client.PublishedMessages.Count > 0);

        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo(ToPayload(FirstValue));
        await trace.WaitForAsync($"Logical tag '{ReadOnlyTagName}' could not be read", Timeout);
    }

    /// <summary>Verifies a value a formatter rejects is traced and later values are published.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Publish_FormatterFailure_IsTracedAndNextValueIsPublishedAsync()
    {
        const string failure = "mitsubishi-formatter-failure";
        using var trace = BridgeTraceRecorder.Start();
        await using var fixture = CreateFixture();
        using var client = new MockMqttClient();
        fixture.Memory.WriteWord(Address, FirstValue);
        var clients = Signal.Emit<IMqttClient>(client);

        using var single = clients
            .PublishMitsubishiTag($"{Topic}/single", Tag, fixture.LogicalTags, FormatSecondValue)
            .Subscribe(static _ => { });
        using var bulk = clients
            .PublishMitsubishiTags($"{Topic}/bulk", fixture.LogicalTags, static value => FormatSecondValue((ushort)value.Value!), TagName)
            .Subscribe(static _ => { });
        await trace.WaitForAsync(failure, Timeout);
        fixture.Memory.WriteWord(Address, SecondValue);
        await WaitUntilAsync(() => HasTopic(client, $"{Topic}/single") && HasTopic(client, $"{Topic}/bulk"));

        await Assert.That(client.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo(ToPayload(SecondValue));

        static string FormatSecondValue(ushort value) => value == SecondValue
            ? ToPayload(value)
            : throw new FormatException(failure);
    }

    /// <summary>Determines whether a client published to a topic.</summary>
    /// <param name="client">The mock client.</param>
    /// <param name="topic">The expected topic.</param>
    /// <returns><see langword="true"/> when a message was published to the topic.</returns>
    private static bool HasTopic(MockMqttClient client, string topic)
    {
        for (var index = 0; index < client.PublishedMessages.Count; index++)
        {
            if (string.Equals(client.PublishedMessages[index].Topic, topic, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Formats a value as an MQTT payload.</summary>
    /// <param name="value">The value to format.</param>
    /// <returns>The invariant payload.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string ToPayload(ushort value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Parses a word and names the rejected payload in the failure.</summary>
    /// <param name="payload">The MQTT payload.</param>
    /// <returns>The parsed value.</returns>
    /// <exception cref="FormatException">Thrown when the payload is not a word.</exception>
    private static ushort ParseValue(string payload) =>
        ushort.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"The payload '{payload}' is not a word.");

    /// <summary>Creates a simulator-backed logical-tag client.</summary>
    /// <returns>The configured fixture.</returns>
    private static Fixture CreateFixture()
    {
        var memory = new MitsubishiSimulatorMemory();
        var transport = new MitsubishiSimulatorTransport(memory);
        var options = new MitsubishiClientOptions(
            "127.0.0.1",
            SimulatorPort,
            MitsubishiFrameType.ThreeE,
            CommunicationDataCode.Binary,
            MitsubishiTransportKind.Tcp);
        var owner = new MitsubishiClient(options, transport, scheduler: null);
        var logicalTags = owner.CreateLogicalTagClient(null, ScanInterval, null);
        logicalTags.RegisterTag(new(
            TagName,
            Address,
            "UInt16",
            new LogicalTagOptions { AccessMode = LogicalTagAccessMode.ReadWrite, ScanInterval = ScanInterval }));
        logicalTags.RegisterTag(new(
            ReadOnlyTagName,
            ReadOnlyAddress,
            "UInt16",
            new LogicalTagOptions { AccessMode = LogicalTagAccessMode.Read, ScanInterval = ScanInterval }));
        return new(memory, transport, options, owner, logicalTags);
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

    /// <summary>Owns simulator-backed logical-tag resources.</summary>
    /// <param name="Memory">The simulator memory.</param>
    /// <param name="Transport">The simulator transport.</param>
    /// <param name="Options">The simulated connection options.</param>
    /// <param name="Owner">The Mitsubishi client.</param>
    /// <param name="LogicalTags">The logical-tag client.</param>
    private sealed record Fixture(
        MitsubishiSimulatorMemory Memory,
        MitsubishiSimulatorTransport Transport,
        MitsubishiClientOptions Options,
        MitsubishiClient Owner,
        MitsubishiLogicalTagClient LogicalTags) : IAsyncDisposable
    {
        /// <summary>The protocol end code of a rejected read.</summary>
        private const ushort ReadFailureCode = 0xC051;

        /// <summary>Answers the next PLC request with a protocol error.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RejectNextRead() =>
            Transport.EnqueueResponse(MitsubishiSimulatorTransport.CreateErrorResponse(Options, ReadFailureCode));

        /// <inheritdoc/>
        public async ValueTask DisposeAsync()
        {
            LogicalTags.Dispose();
            await Owner.DisposeAsync();
        }
    }
}
