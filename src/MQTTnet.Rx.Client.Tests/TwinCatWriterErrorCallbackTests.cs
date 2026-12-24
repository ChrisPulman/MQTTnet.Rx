// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using System.Globalization;
using System.Runtime.CompilerServices;
using IoT.Driver.Core;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using CP.Collections.Reactive;
using IoT.Driver.TwinCATRx.Core.Reactive;
using IoT.Driver.TwinCATRx.Reactive;
using MQTTnet.Rx.Client.Reactive;
using MQTTnet.Rx.TwinCAT.Reactive;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using CP.Collections;
using IoT.Driver.TwinCATRx;
using IoT.Driver.TwinCATRx.Core;
using MQTTnet.Rx.TwinCAT;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the TwinCAT writers that report failures to a callback.</summary>
public sealed class TwinCatWriterErrorCallbackTests
{
    /// <summary>The integer ADS symbol.</summary>
    private const string Variable = ".Main.Callback";

    /// <summary>The structure member.</summary>
    private const string MemberName = "Value";

    /// <summary>The payload no parser accepts.</summary>
    private const string InvalidPayload = "not-a-number";

    /// <summary>The topic of bridges that are never used.</summary>
    private const string UnusedTopic = "tc/callback/unused";

    /// <summary>The number of bridges that observe one failed message sequence.</summary>
    private const int ExpectedSourceErrors = 2;

    /// <summary>The value written after a failure.</summary>
    private const int NextValue = 42;

    /// <summary>The upper bound for asynchronous work.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The write limit of tests in which the PLC always answers.</summary>
    private static readonly TimeSpan LongWriteTimeout = TimeSpan.FromMinutes(1);

    /// <summary>Verifies every value writer reports an invalid payload and writes the next one.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ValueWriters_ReportFailuresForEveryClientSequenceAsync()
    {
        using var raw = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();
        var clients = Signal.Emit<IMqttClient>(raw);
        var resilientClients = Signal.Emit<IResilientMqttClient>(resilient);
        var asyncClients = SignalAsync.Return<IMqttClient>(raw);
        var asyncResilientClients = SignalAsync.Return<IResilientMqttClient>(resilient);

        await AssertValueWritersReportAsync(
            new(
                (topic, plc, onError) => clients.SubscribeTcTag(topic, Variable, plc, ParseInteger, onError),
                (topic, plc, onError) => clients.SubscribeTcTag(topic, Variable, plc, "id", ParseInteger, onError),
                (topic, table, onError) => clients.SubscribeTcStructMember(topic, MemberName, table, ParseInteger, onError),
                (topic, table, onError) => clients.SubscribeTcStructWrite(topic, MemberName, table, ParseInteger, onError)),
            raw.SimulateMessageReceivedAsync,
            "tc/callback/raw");
        await AssertValueWritersReportAsync(
            new(
                (topic, plc, onError) => resilientClients.SubscribeTcTag(topic, Variable, plc, ParseInteger, onError),
                (topic, plc, onError) => resilientClients.SubscribeTcTag(topic, Variable, plc, "id", ParseInteger, onError),
                (topic, table, onError) => resilientClients.SubscribeTcStructMember(topic, MemberName, table, ParseInteger, onError),
                (topic, table, onError) => resilientClients.SubscribeTcStructWrite(topic, MemberName, table, ParseInteger, onError)),
            resilient.SimulateMessageReceivedAsync,
            "tc/callback/resilient");
        await AssertValueWritersReportAsync(
            new(
                (topic, plc, onError) => asyncClients.SubscribeTcTag(topic, Variable, plc, ParseInteger, onError),
                (topic, plc, onError) => asyncClients.SubscribeTcTag(topic, Variable, plc, "id", ParseInteger, onError),
                (topic, table, onError) => asyncClients.SubscribeTcStructMember(topic, MemberName, table, ParseInteger, onError),
                (topic, table, onError) => asyncClients.SubscribeTcStructWrite(topic, MemberName, table, ParseInteger, onError)),
            raw.SimulateMessageReceivedAsync,
            "tc/callback/async/raw");
        await AssertValueWritersReportAsync(
            new(
                (topic, plc, onError) => asyncResilientClients.SubscribeTcTag(topic, Variable, plc, ParseInteger, onError),
                (topic, plc, onError) => asyncResilientClients.SubscribeTcTag(topic, Variable, plc, "id", ParseInteger, onError),
                (topic, table, onError) => asyncResilientClients.SubscribeTcStructMember(topic, MemberName, table, ParseInteger, onError),
                (topic, table, onError) => asyncResilientClients.SubscribeTcStructWrite(topic, MemberName, table, ParseInteger, onError)),
            resilient.SimulateMessageReceivedAsync,
            "tc/callback/async/resilient");
    }

    /// <summary>Verifies every logical-tag writer reports an invalid payload and writes the next one.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LogicalWriters_ReportFailuresForEveryClientSequenceAsync()
    {
        const string tag = ManualTwinCatPlc.FirstTagName;
        using var raw = new MockMqttClient();
        using var resilient = new MockResilientMqttClient();
        var clients = Signal.Emit<IMqttClient>(raw);
        var resilientClients = Signal.Emit<IResilientMqttClient>(resilient);
        var asyncClients = SignalAsync.Return<IMqttClient>(raw);
        var asyncResilientClients = SignalAsync.Return<IResilientMqttClient>(resilient);

        await AssertLogicalWritersReportAsync(
            [
                (topic, tags, onError) => clients.SubscribeTcLogicalTag(topic, tag, tags, ParseInteger, onError),
                (topic, tags, onError) => clients.SubscribeTcLogicalTag(topic, tag, tags, ParseInteger, onError, LongWriteTimeout),
                (topic, tags, onError) => clients.SubscribeTcLogicalTags(topic, tags, ParseTags, onError),
                (topic, tags, onError) => clients.SubscribeTcLogicalTags(topic, tags, ParseTags, onError, LongWriteTimeout),
            ],
            raw.SimulateMessageReceivedAsync,
            "tc/callback/logical/raw");
        await AssertLogicalWritersReportAsync(
            [
                (topic, tags, onError) => resilientClients.SubscribeTcLogicalTag(topic, tag, tags, ParseInteger, onError),
                (topic, tags, onError) => resilientClients.SubscribeTcLogicalTag(topic, tag, tags, ParseInteger, onError, LongWriteTimeout),
                (topic, tags, onError) => resilientClients.SubscribeTcLogicalTags(topic, tags, ParseTags, onError),
                (topic, tags, onError) => resilientClients.SubscribeTcLogicalTags(topic, tags, ParseTags, onError, LongWriteTimeout),
            ],
            resilient.SimulateMessageReceivedAsync,
            "tc/callback/logical/resilient");
        await AssertLogicalWritersReportAsync(
            [
                (topic, tags, onError) => asyncClients.SubscribeTcLogicalTag(topic, tag, tags, ParseInteger, onError),
                (topic, tags, onError) => asyncClients.SubscribeTcLogicalTag(topic, tag, tags, ParseInteger, onError, LongWriteTimeout),
                (topic, tags, onError) => asyncClients.SubscribeTcLogicalTags(topic, tags, ParseTags, onError),
                (topic, tags, onError) => asyncClients.SubscribeTcLogicalTags(topic, tags, ParseTags, onError, LongWriteTimeout),
            ],
            raw.SimulateMessageReceivedAsync,
            "tc/callback/logical/async/raw");
        await AssertLogicalWritersReportAsync(
            [
                (topic, tags, onError) => asyncResilientClients.SubscribeTcLogicalTag(topic, tag, tags, ParseInteger, onError),
                (topic, tags, onError) => asyncResilientClients.SubscribeTcLogicalTag(topic, tag, tags, ParseInteger, onError, LongWriteTimeout),
                (topic, tags, onError) => asyncResilientClients.SubscribeTcLogicalTags(topic, tags, ParseTags, onError),
                (topic, tags, onError) => asyncResilientClients.SubscribeTcLogicalTags(topic, tags, ParseTags, onError, LongWriteTimeout),
            ],
            resilient.SimulateMessageReceivedAsync,
            "tc/callback/logical/async/resilient");
    }

    /// <summary>Verifies the writers reject missing arguments and invalid timeouts.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Writers_ValidateArgumentsAsync()
    {
        using var plc = new ManualTwinCatPlc();
        using var tags = plc.CreateLogicalTags();
        using var table = new HashTableRx(useUpperCase: false);
        var clients = Signal.None<IMqttClient>();
        IObservableAsync<IMqttClient> missingClients = null!;
        IObservableAsync<IResilientMqttClient> missingResilientClients = null!;

        await Assert.That(() => clients.SubscribeTcTag(UnusedTopic, Variable, null!, ParseInteger, null)).Throws<ArgumentNullException>();
        await Assert.That(() => clients.SubscribeTcStructMember(UnusedTopic, MemberName, table, (Func<string, int>)null!, null))
            .Throws<ArgumentNullException>();
        await Assert.That(() => clients.SubscribeTcLogicalTag(UnusedTopic, null!, tags, ParseInteger, null)).Throws<ArgumentNullException>();
        await Assert.That(() => clients.SubscribeTcLogicalTags(UnusedTopic, tags, ParseTags, null, TimeSpan.Zero))
            .Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => clients.SubscribeTcLogicalTags(UnusedTopic, tags, ParseTags, null, -LongWriteTimeout))
            .Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => missingClients.SubscribeTcStructMember(UnusedTopic, MemberName, table, ParseInteger, null))
            .Throws<ArgumentNullException>();
        await Assert.That(() => missingResilientClients.SubscribeTcLogicalTags(UnusedTopic, tags, ParseTags, null))
            .Throws<ArgumentNullException>();
        using var unlimited = clients.SubscribeTcLogicalTags(
            UnusedTopic,
            tags,
            ParseTags,
            null,
            System.Threading.Timeout.InfiniteTimeSpan);
        await Assert.That(unlimited).IsNotNull();
    }

    /// <summary>Verifies a write the PLC never confirms is reported and does not block the next one.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task UnansweredWrite_IsReportedAsTimeoutAndNextPayloadIsWrittenAsync()
    {
        const string topic = "tc/callback/timeout";
        using var limit = new CancellationTokenSource(Timeout);
        using var client = new MockMqttClient();
        using var plc = new ManualTwinCatPlc();
        using var tags = plc.CreateLogicalTags();
        var time = new ManualTimeProvider();
        var errors = System.Threading.Channels.Channel.CreateUnbounded<Exception>();
        using var bridge = TwinCatLogicalTagWriter.Subscribe(
            Signal.Emit<IMqttClient>(client).SubscribeToTopic(topic),
            tags,
            ParseTags,
            error => _ = errors.Writer.TryWrite(error),
            LongWriteTimeout,
            time);

        await client.SimulateMessageReceivedAsync(topic, "1");
        await client.SimulateMessageReceivedAsync(topic, ToPayload(NextValue));
        _ = await plc.NextReadAsync(limit.Token);
        time.Expire();
        var error = await errors.Reader.ReadAsync(limit.Token);
        plc.Answer(await plc.NextReadAsync(limit.Token));
        var written = await plc.NextWriteAsync(limit.Token);

        await Assert.That(error).IsTypeOf<TimeoutException>();
        await Assert.That(written.First).IsEqualTo(NextValue);
    }

    /// <summary>Verifies disposal cancels the active write without a report and lets other bridges write.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Dispose_CancelsActiveWriteSilentlyAsync()
    {
        using var limit = new CancellationTokenSource(Timeout);
        using var client = new MockMqttClient();
        using var plc = new ManualTwinCatPlc();
        using var tags = plc.CreateLogicalTags();
        var clients = Signal.Emit<IMqttClient>(client);
        var errors = new List<Exception>();
        var disposed = clients.SubscribeTcLogicalTags("tc/callback/disposed", tags, ParseTags, errors.Add);
        using var active = clients.SubscribeTcLogicalTags("tc/callback/active", tags, ParseTags, errors.Add);

        await client.SimulateMessageReceivedAsync("tc/callback/disposed", "1");
        _ = await plc.NextReadAsync(limit.Token);
        disposed.Dispose();
        await client.SimulateMessageReceivedAsync("tc/callback/active", ToPayload(NextValue));
        plc.Answer(await plc.NextReadAsync(limit.Token));
        var written = await plc.NextWriteAsync(limit.Token);

        await Assert.That(written.First).IsEqualTo(NextValue);
        await Assert.That(errors).IsEmpty();
    }

    /// <summary>Verifies a failed message sequence is reported.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SourceFailure_IsReportedAsync()
    {
        using var plc = new ManualTwinCatPlc();
        using var tags = plc.CreateLogicalTags();
        using var messages = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        var errors = new List<Exception>();
        var failure = new InvalidOperationException("tc-source-failure");
        using var logical = TwinCatLogicalTagWriter.Subscribe(messages, tags, ParseTags, errors.Add, LongWriteTimeout, TimeProvider.System);
        using var value = messages.Subscribe(new TwinCatWriteObserver(static _ => { }, errors.Add));

        messages.OnError(failure);

        await Assert.That(errors).Count().IsEqualTo(ExpectedSourceErrors);
        await Assert.That(errors.TrueForAll(error => ReferenceEquals(error, failure))).IsTrue();
    }

    /// <summary>Asserts every value writer of one client sequence reports a failure and continues.</summary>
    /// <param name="writers">Creates the bridges.</param>
    /// <param name="send">Delivers one MQTT message.</param>
    /// <param name="topic">The topic prefix.</param>
    /// <returns>A task representing the assertions.</returns>
    private static async Task AssertValueWritersReportAsync(ValueWriters writers, Func<string, string, Task> send, string topic)
    {
        var errors = new List<Exception>();
        using var ads = new InMemoryAdsClient();
        using var idAds = new InMemoryAdsClient();
        using var table = new HashTableRx(useUpperCase: false);
        using var clonedTable = new HashTableRx(useUpperCase: false);
        Connect(ads);
        Connect(idAds);
        using var tag = writers.Tag($"{topic}/tag", ads, errors.Add);
        using var id = writers.CorrelatedTag($"{topic}/id", idAds, errors.Add);
        using var member = writers.Member($"{topic}/member", table, errors.Add);
        using var clone = writers.MemberCopy($"{topic}/clone", clonedTable, errors.Add);

        string[] names = ["tag", "id", "member", "clone"];
        foreach (var name in names)
        {
            await send($"{topic}/{name}", InvalidPayload);
            await send($"{topic}/{name}", ToPayload(NextValue));
        }

        await Assert.That(errors).Count().IsEqualTo(names.Length);
        await Assert.That(ads.TryGetValue<int>(Variable, out var written) && written == NextValue).IsTrue();
        await Assert.That(idAds.TryGetValue<int>(Variable, out var idWritten) && idWritten == NextValue).IsTrue();
        await Assert.That(table[MemberName]).IsEqualTo(NextValue);
        await Assert.That(clonedTable[MemberName]).IsEqualTo(NextValue);
    }

    /// <summary>Asserts every logical-tag writer of one client sequence reports a failure and continues.</summary>
    /// <param name="writers">Creates the bridges.</param>
    /// <param name="send">Delivers one MQTT message.</param>
    /// <param name="topic">The topic prefix.</param>
    /// <returns>A task representing the assertions.</returns>
    private static async Task AssertLogicalWritersReportAsync(
        Func<string, TwinCatLogicalTagClient, Action<Exception>, IDisposable>[] writers,
        Func<string, string, Task> send,
        string topic)
    {
        using var limit = new CancellationTokenSource(Timeout);
        for (var index = 0; index < writers.Length; index++)
        {
            var bridgeTopic = $"{topic}/{ToPayload(index)}";
            var errors = new List<Exception>();
            using var plc = new ManualTwinCatPlc();
            using var tags = plc.CreateLogicalTags();
            using var bridge = writers[index](bridgeTopic, tags, errors.Add);

            await send(bridgeTopic, InvalidPayload);
            await send(bridgeTopic, ToPayload(NextValue));
            plc.Answer(await plc.NextReadAsync(limit.Token));
            var written = await plc.NextWriteAsync(limit.Token);

            await Assert.That(written.First).IsEqualTo(NextValue);
            await Assert.That(errors).Count().IsEqualTo(1);
            await Assert.That(errors[0]).IsTypeOf<FormatException>();
        }
    }

    /// <summary>Connects a simulator that has one integer symbol.</summary>
    /// <param name="ads">The simulator to connect.</param>
    private static void Connect(InMemoryAdsClient ads)
    {
        _ = ads.RegisterSymbol(Variable, 0);
        ads.Connect(new Settings { AdsAddress = "in-memory", SettingsId = "twincat-callback" });
    }

    /// <summary>Parses a payload as the value of the first structure member.</summary>
    /// <param name="payload">The payload to parse.</param>
    /// <returns>The value to write.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IReadOnlyCollection<LogicalTagValue> ParseTags(string payload) =>
        [new(ManualTwinCatPlc.FirstTagName, ParseInteger(payload), TimeProvider.System.GetUtcNow(), "Good")];

    /// <summary>Parses an integer payload.</summary>
    /// <param name="payload">The payload to parse.</param>
    /// <returns>The parsed number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ParseInteger(string payload) => int.Parse(payload, CultureInfo.InvariantCulture);

    /// <summary>Formats a number as a payload.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The payload.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string ToPayload(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Creates timers that expire when the test says so.</summary>
    private sealed class ManualTimeProvider : TimeProvider
    {
        /// <summary>The callback of the latest timer.</summary>
        private Action _expire = static () => { };

        /// <inheritdoc/>
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _expire = () => callback(state);
            return new ManualTimer();
        }

        /// <summary>Expires the latest timer.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Expire() => _expire();
    }

    /// <summary>Represents a timer without a schedule.</summary>
    private sealed class ManualTimer : ITimer
    {
        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        /// <inheritdoc/>
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>Creates the value writers of one client sequence.</summary>
    /// <param name="Tag">Writes an ADS symbol.</param>
    /// <param name="CorrelatedTag">Writes an ADS symbol with a correlation identifier.</param>
    /// <param name="Member">Writes a hash-table member.</param>
    /// <param name="MemberCopy">Writes a member through a copy of the structure.</param>
    private sealed record ValueWriters(
        Func<string, IRxTcAdsClient, Action<Exception>, IDisposable> Tag,
        Func<string, IRxTcAdsClient, Action<Exception>, IDisposable> CorrelatedTag,
        Func<string, HashTableRx, Action<Exception>, IDisposable> Member,
        Func<string, HashTableRx, Action<Exception>, IDisposable> MemberCopy);
}
#endif
