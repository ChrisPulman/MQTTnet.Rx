// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Advanced;
#if REACTIVE_SHIM
using CP.Collections.Reactive;
using IoT.Driver.TwinCATRx.Reactive;
using MQTTnet.Rx.TwinCAT.Reactive;
using ISettings = IoT.Driver.TwinCATRx.Core.Reactive.ISettings;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using CP.Collections;
using IoT.Driver.TwinCATRx;
using MQTTnet.Rx.TwinCAT;
using ISettings = IoT.Driver.TwinCATRx.Core.ISettings;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that one failed member never ends a TwinCAT structure publication.</summary>
public sealed class TwinCatStructureFailureIsolationTests
{
    /// <summary>The topic prefix of the published members.</summary>
    private const string TopicPrefix = "tc/structure";

    /// <summary>The member that is published after a failure.</summary>
    private const string PressureMember = "Pressure";

    /// <summary>The member that fails.</summary>
    private const string BrokenMember = "Broken";

    /// <summary>The array member.</summary>
    private const string CurveMember = "Curve";

    /// <summary>The first published value.</summary>
    private const int FirstValue = 11;

    /// <summary>The second published value.</summary>
    private const int SecondValue = 12;

    /// <summary>The number of message sequences that end with an error.</summary>
    private const int ExpectedTerminations = 2;

    /// <summary>The finite element of the array member.</summary>
    private const float FiniteElement = 2;

    /// <summary>The upper bound for asynchronous work.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies a publish that fails while the client is disconnected does not end the publication.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task RawPublish_WhileDisconnected_IsReportedAndNextChangeIsPublishedAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);
        structure[PressureMember] = FirstValue;
        var errors = new List<Exception>();
        var failures = new List<Exception>();
        var published = new List<string>();
        var client = Substitute.For<IMqttClient>();
        _ = client.PublishAsync(Arg.Any<MqttApplicationMessage>(), Arg.Any<CancellationToken>()).Returns(
            static _ => Task.FromException<MqttClientPublishResult>(new InvalidOperationException("tc-client-disconnected")),
            call =>
            {
                published.Add(call.Arg<MqttApplicationMessage>().ConvertPayloadToString());
                return Task.FromResult(new MqttClientPublishResult(0, MqttClientPublishReasonCode.Success, string.Empty, []));
            });

        using var publication = Signal.Emit(client)
            .PublishTcStructure(structure, CreateOptions(errors.Add))
            .Subscribe(static _ => { }, failures.Add);
        structure[PressureMember] = SecondValue;

        await Assert.That(failures).IsEmpty();
        await Assert.That(errors).Count().IsEqualTo(1);
        await Assert.That(published).IsEquivalentTo(["12"]);
    }

    /// <summary>Verifies a message the resilient queue rejects does not end the publication.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ResilientPublish_RejectedMessage_IsReportedAndNextChangeIsPublishedAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);
        structure[PressureMember] = FirstValue;
        var errors = new List<Exception>();
        var failures = new List<Exception>();
        var published = new List<string>();
        var client = Substitute.For<IResilientMqttClient>();
        using var processed = new TestSignal<ApplicationMessageProcessedEventArgs>();
        _ = client.ApplicationMessageProcessed.Returns(processed);
        _ = client.EnqueueAsync(Arg.Any<MqttApplicationMessage>()).Returns(
            static _ => Task.FromException(new InvalidOperationException("tc-queue-rejected")),
            call =>
            {
                published.Add(call.Arg<MqttApplicationMessage>().ConvertPayloadToString());
                return Task.CompletedTask;
            });

        using var publication = Signal.Emit(client)
            .PublishTcStructure(structure, CreateOptions(errors.Add))
            .Subscribe(static _ => { }, failures.Add);
        structure[PressureMember] = SecondValue;

        await Assert.That(failures).IsEmpty();
        await Assert.That(errors).Count().IsEqualTo(1);
        await Assert.That(published).IsEquivalentTo(["12"]);
    }

    /// <summary>Verifies an array that contains NaN and infinity is published with named literals.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task NotFiniteArrayElements_ArePublishedAsNamedLiteralsAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);
        structure[PressureMember] = FirstValue;
        var messages = new List<(string Topic, string Payload)>();
        var failures = new List<Exception>();

        using var subscription = structure
            .ObserveTcStructureMessages(CreateOptions(null))
            .Subscribe(messages.Add, failures.Add);
        structure[CurveMember] = new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, FiniteElement };
        structure[PressureMember] = SecondValue;

        await Assert.That(failures).IsEmpty();
        await Assert.That(messages).Contains(($"{TopicPrefix}/{CurveMember}", "[\"NaN\",\"Infinity\",\"-Infinity\",2]"));
        await Assert.That(messages).Contains(($"{TopicPrefix}/{PressureMember}", "12"));
    }

    /// <summary>Verifies a member that cannot be converted to a message is reported and the other members are published.</summary>
    /// <param name="stage">The callback that fails.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(nameof(TwinCatStructureOptions.MemberFilter))]
    [Arguments(nameof(TwinCatStructureOptions.TopicFactory))]
    [Arguments(nameof(TwinCatStructureOptions.PayloadFormatter))]
    public async Task FailedMember_IsReportedAndOtherMembersArePublishedAsync(string stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        using var structure = new HashTableRx(useUpperCase: false);
        structure[BrokenMember] = FirstValue;
        structure[PressureMember] = FirstValue;
        var messages = new List<(string Topic, string Payload)>();
        var failures = new List<Exception>();
        var errors = new List<Exception>();
        var options = CreateOptions(errors.Add);
        options.MemberFilter = name =>
        {
            ThrowIfBroken(stage, nameof(options.MemberFilter), name);
            return true;
        };
        options.TopicFactory = (prefix, name) =>
        {
            ThrowIfBroken(stage, nameof(options.TopicFactory), name);
            return $"{prefix}/{name}";
        };
        options.PayloadFormatter = value =>
        {
            ThrowIfBroken(stage, nameof(options.PayloadFormatter), value.MemberName);
            return $"{value.Value}";
        };

        using var subscription = structure.ObserveTcStructureMessages(options).Subscribe(messages.Add, failures.Add);
        structure[PressureMember] = SecondValue;

        await Assert.That(failures).IsEmpty();
        await Assert.That(errors).Count().IsEqualTo(1);
        await Assert.That(errors[0].Message).IsEqualTo($"{stage} rejected {BrokenMember}");
        await Assert.That(messages).Contains(($"{TopicPrefix}/{PressureMember}", "12"));
    }

    /// <summary>Verifies a failure is traced when the options have no error handler.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task FailedMember_WithoutErrorHandler_IsTracedAsync()
    {
        const string failure = "tc-structure-format-failure";
        using var trace = BridgeTraceRecorder.Start();
        using var structure = new HashTableRx(useUpperCase: false);
        structure[PressureMember] = FirstValue;
        var failures = new List<Exception>();
        var options = CreateOptions(null);
        options.PayloadFormatter = static _ => throw new FormatException(failure);

        using var subscription = structure.ObserveTcStructureMessages(options).Subscribe(static _ => { }, failures.Add);

        await Assert.That(failures).IsEmpty();
        await Assert.That(trace.Contains(failure)).IsTrue();
    }

    /// <summary>Verifies an error handler that throws does not end the publication.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ThrowingErrorHandler_DoesNotEndPublicationAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);
        structure[BrokenMember] = FirstValue;
        var messages = new List<(string Topic, string Payload)>();
        var failures = new List<Exception>();
        var options = CreateOptions(static error => throw new InvalidOperationException("tc-handler-failure", error));
        options.PayloadFormatter = static value =>
        {
            ThrowIfBroken(BrokenMember, BrokenMember, value.MemberName);
            return $"{value.Value}";
        };

        using var subscription = structure.ObserveTcStructureMessages(options).Subscribe(messages.Add, failures.Add);
        structure[PressureMember] = SecondValue;

        await Assert.That(failures).IsEmpty();
        await Assert.That(messages).Contains(($"{TopicPrefix}/{PressureMember}", "12"));
    }

    /// <summary>Verifies the publication starts when the linked callback throws.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ThrowingLinkedCallback_IsReportedAndPublicationStartsAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);
        using var ads = new InMemoryAdsClient();
        var errors = new List<Exception>();
        var started = 0;
        var options = CreateOptions(errors.Add);
        options.StructureLinked = static _ => throw new InvalidOperationException("tc-linked-callback");
        using var bridge = new TwinCatStructureBridgeExtensions.TwinCatStructureOwnedBridge(options, () => ads, _ =>
        {
            started++;
            return Substitute.For<IDisposable>();
        });

        bridge.PublishLinkedStructure(structure);

        await Assert.That(started).IsEqualTo(1);
        await Assert.That(errors).Count().IsEqualTo(1);
    }

    /// <summary>Verifies the ADS client is released when the bridge is disposed while a connect attempt fails.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DisposeDuringFailingConnect_ReleasesAdsClientAsync()
    {
        using var release = new ManualResetEventSlim();
        using var adsErrors = new TestSignal<Exception>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ads = Substitute.For<IRxTcAdsClient>();
        _ = ads.ErrorReceived.Returns(adsErrors);
        ads.When(static client => client.Connect(Arg.Any<ISettings>())).Do(call =>
        {
            _ = entered.TrySetResult();
            _ = release.Wait(Timeout);
            throw new InvalidOperationException("tc-connect-failure");
        });
        var errors = new List<Exception>();
        var bridge = new TwinCatStructureBridgeExtensions.TwinCatStructureOwnedBridge(
            CreateOptions(errors.Add),
            () => ads,
            static _ => Substitute.For<IDisposable>());

        var connect = Task.Run(bridge.ConnectAndPublish);
        await entered.Task.WaitAsync(Timeout);
        bridge.Dispose();
        release.Set();
        await connect.WaitAsync(Timeout);

        ads.Received(1).Dispose();
        await Assert.That(errors).IsEmpty();
    }

    /// <summary>Verifies a failed table sequence ends the messages with its error.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task FailedTableSequence_EndsMessagesOnceAsync()
    {
        using var structure = new FaultyTable();
        structure[PressureMember] = FirstValue;
        var failure = new InvalidOperationException("tc-table-failure");
        var failures = new List<Exception>();
        var messages = new List<(string Topic, string Payload)>();
        var state = new TwinCatStructureBridgeExtensions.TwinCatStructurePublicationState(
            Witness.Create<(string Topic, string Payload)>(messages.Add, failures.Add));

        using var subscription = structure.ObserveTcStructureMessages(CreateOptions(null)).Subscribe(messages.Add, failures.Add);
        structure.Fail(failure);
        state.TryError(failure);
        state.TryError(failure);
        state.Synchronize(() => state.TryPublish(PressureMember, TopicPrefix, string.Empty, force: true));

        await Assert.That(messages).Count().IsEqualTo(1);
        await Assert.That(failures).Count().IsEqualTo(ExpectedTerminations);
        await Assert.That(failures.TrueForAll(error => ReferenceEquals(error, failure))).IsTrue();
    }

    /// <summary>Verifies an owned bridge reports a failed client sequence.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OwnedBridge_FailedClientSequence_IsReportedAsync()
    {
        var ads = new InMemoryAdsClient();
        _ = ads.RegisterStructure("GVL.Rig", new Rig { Pressure = FirstValue });
        var failure = new InvalidOperationException("tc-client-sequence");
        var reported = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var bridge = Signal.Fail<IMqttClient>(failure)
            .PublishTcStructure(CreateOptions(error => _ = reported.TrySetResult(error)), () => ads);

        await Assert.That(await reported.Task.WaitAsync(Timeout)).IsSameReferenceAs(failure);
    }

    /// <summary>Creates the publication settings.</summary>
    /// <param name="onError">Receives the reported failures.</param>
    /// <returns>The settings.</returns>
    private static TwinCatStructureOptions CreateOptions(Action<Exception>? onError) =>
        new() { AmsNetId = "127.0.0.1.1.1", PlcVariable = "GVL.Rig", TopicPrefix = TopicPrefix, ErrorHandler = onError };

    /// <summary>Fails for the broken member in the selected stage.</summary>
    /// <param name="selected">The stage that fails.</param>
    /// <param name="current">The running stage.</param>
    /// <param name="memberName">The converted member.</param>
    /// <exception cref="InvalidOperationException">The stage rejects the member.</exception>
    private static void ThrowIfBroken(string selected, string current, string memberName)
    {
        if (selected == current && memberName == BrokenMember)
        {
            throw new InvalidOperationException($"{current} rejected {memberName}");
        }
    }

    /// <summary>Provides the members of the PLC structure.</summary>
    private sealed class Rig
    {
        /// <summary>Gets or sets the measured pressure.</summary>
        public int Pressure { get; set; }
    }

    /// <summary>Provides a table whose sequence can fail.</summary>
    private sealed class FaultyTable : HashTableRx
    {
        /// <summary>Initializes a new instance of the <see cref="FaultyTable"/> class.</summary>
        internal FaultyTable()
            : base(useUpperCase: false)
        {
        }

        /// <summary>Ends the sequence with an error.</summary>
        /// <param name="error">The error.</param>
        internal void Fail(Exception error) => Subject.OnError(error);
    }
}
#endif
