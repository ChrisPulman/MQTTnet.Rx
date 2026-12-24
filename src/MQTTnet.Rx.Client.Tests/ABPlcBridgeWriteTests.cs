// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using IoT.Driver.ABPlcRx.Reactive;
using MQTTnet.Rx.ABPlc.Reactive;
#else
using IoT.Driver.ABPlcRx;
using MQTTnet.Rx.ABPlc;
#endif
using IoT.Driver.Core;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that MQTT-to-Allen-Bradley writes survive failures and report them.</summary>
public sealed class ABPlcBridgeWriteTests
{
    /// <summary>The MQTT topic that carries the values to write.</summary>
    private const string Topic = "ab/writes";

    /// <summary>The variable that accepts writes.</summary>
    private const string AcceptedVariable = "Accepted";

    /// <summary>The variable whose writes the controller rejects.</summary>
    private const string RejectedVariable = "Rejected";

    /// <summary>A variable that the controller does not know.</summary>
    private const string UnknownVariable = "Unknown";

    /// <summary>The physical tag that accepts writes.</summary>
    private const string AcceptedPhysicalTag = "Program:Writes.Accepted";

    /// <summary>The physical tag whose writes the controller rejects.</summary>
    private const string RejectedPhysicalTag = "Program:Writes.Rejected";

    /// <summary>A payload that is not a number.</summary>
    private const string MalformedPayload = "abc";

    /// <summary>The first value to write.</summary>
    private const int FirstValue = 1;

    /// <summary>The value that the controller rejects.</summary>
    private const int RejectedValue = 2;

    /// <summary>The last value to write.</summary>
    private const int LastValue = 3;

    /// <summary>The status of a write to a controller that cannot be reached.</summary>
    private const int BadConnectionStatus = -3;

    /// <summary>The longest wait for an expected event.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a malformed payload or failed write does not stop later writes or other subscribers.</summary>
    /// <param name="clientKind">The client sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task TagWrites_ContinueAfterFailuresAsync([Matrix] BridgeClientKind clientKind)
    {
        using var client = new TopicSender(clientKind);
        var written = new ValueRecorder<int>();
        var neighbour = new ValueRecorder<string>();
        var plc = CreatePlc(written);
        using var writes = clientKind switch
        {
            BridgeClientKind.Standard => client.Raw.SubscribeABPlcTag(Topic, AcceptedVariable, plc, ParseValue),
            BridgeClientKind.Resilient => client.Resilient.SubscribeABPlcTag(Topic, AcceptedVariable, plc, ParseValue),
            BridgeClientKind.AsynchronousStandard => client.AsynchronousRaw.SubscribeABPlcTag(Topic, AcceptedVariable, plc, ParseValue),
            _ => client.AsynchronousResilient.SubscribeABPlcTag(Topic, AcceptedVariable, plc, ParseValue),
        };
        using var other = client.Messages(Topic).Subscribe(
            message => neighbour.Add(message.ApplicationMessage.ConvertPayloadToString()));

        await SendAllAsync(client);

        await Assert.That(written.Values).IsEquivalentTo([FirstValue, LastValue]);
        await Assert.That(neighbour.Values).IsEquivalentTo(["1", MalformedPayload, "2", "3"]);
    }

    /// <summary>Verifies that the callback receives each tag write failure in order.</summary>
    /// <param name="clientKind">The client sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task TagFailures_ReachCallbackAsync([Matrix] BridgeClientKind clientKind)
    {
        using var client = new TopicSender(clientKind);
        var written = new ValueRecorder<int>();
        var errors = new ValueRecorder<Exception>();
        var plc = CreatePlc(written);
        using var writes = clientKind switch
        {
            BridgeClientKind.Standard => client.Raw.SubscribeABPlcTag(Topic, AcceptedVariable, plc, ParseValue, errors.Add),
            BridgeClientKind.Resilient => client.Resilient.SubscribeABPlcTag(Topic, AcceptedVariable, plc, ParseValue, errors.Add),
            BridgeClientKind.AsynchronousStandard => client.AsynchronousRaw.SubscribeABPlcTag(Topic, AcceptedVariable, plc, ParseValue, errors.Add),
            _ => client.AsynchronousResilient.SubscribeABPlcTag(Topic, AcceptedVariable, plc, ParseValue, errors.Add),
        };

        await SendAllAsync(client);

        await Assert.That(written.Values).IsEquivalentTo([FirstValue, LastValue]);
        await Assert.That(errors.Values.Count).IsEqualTo(RejectedValue);
        await Assert.That(errors.Values[0]).IsTypeOf<FormatException>();
        await Assert.That(errors.Values[1]).IsTypeOf<IOException>();
    }

    /// <summary>Verifies that tag write failures are traced without a callback and when the callback itself fails.</summary>
    /// <param name="useCallback">Whether to use a callback that throws.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TagFailures_AreTracedAsync(bool useCallback)
    {
        using var trace = TraceRecorder.Start();
        using var client = new TopicSender(false);
        var text = $"tag failure {Guid.NewGuid()}";
        Action<Exception>? onError = useCallback ? _ => throw new InvalidOperationException(text) : null;
        Func<string, int> payloadFactory = _ => throw new FormatException(text);
        using var writes = client.Raw.SubscribeABPlcTag(
            Topic,
            AcceptedVariable,
            Substitute.For<IABPlcRx>(),
            payloadFactory,
            onError);

        await client.SendAsync(Topic, FirstValue);

        await trace.WaitForTextAsync(useCallback ? $"{nameof(InvalidOperationException)}: {text}" : text, Timeout);
    }

    /// <summary>Verifies that a tag write reports a variable that the controller rejects or does not know.</summary>
    /// <param name="variable">The variable that is not written.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(RejectedVariable)]
    [Arguments(UnknownVariable)]
    public async Task TagWrites_ReportRejectedOrUnknownVariableAsync(string variable)
    {
        using var simulator = CreateSimulator();
        using var client = new TopicSender(false);
        var errors = new ValueRecorder<Exception>();
        using var writes = client.Raw.SubscribeABPlcTag(Topic, variable, simulator, ParseValue, errors.Add);

        await client.SendAsync(Topic, LastValue);
        var reported = await errors.WaitForCountAsync(1, Timeout);

        await Assert.That(reported.Count).IsEqualTo(1);
        await Assert.That(reported[0]).IsTypeOf<InvalidOperationException>();
        await Assert.That(reported[0].Message).Contains(variable);
    }

    /// <summary>Verifies that a tag write reaches the controller while a bulk write of another bridge is active.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    /// <remarks>The driver turns its automatic writes off while it writes several variables.</remarks>
    [Test]
    public async Task TagWrite_DuringBulkWrite_ReachesTheControllerAsync()
    {
        const string bulkTopic = "ab/bulk";
        using var simulator = CreateSimulator();
        using var client = new TopicSender(false);
        var bulkErrors = new ValueRecorder<Exception>();
        using var writes = client.Raw.SubscribeABPlcTag(Topic, AcceptedVariable, simulator, ParseValue);
        using var bulkWrites = client.Raw.SubscribeABPlcTags(
            bulkTopic,
            simulator,
            payload => new CallbackValues(RejectedVariable, ParseValue(payload), () => client.SendAsync(Topic, LastValue)),
            bulkErrors.Add);

        await client.SendAsync(bulkTopic, FirstValue);
        _ = await bulkErrors.WaitForCountAsync(1, Timeout);
        using var limit = new CancellationTokenSource(Timeout);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1));
        while (simulator.GetTagValue(AcceptedPhysicalTag, 0) != LastValue)
        {
            _ = await timer.WaitForNextTickAsync(limit.Token);
        }

        await Assert.That(simulator.AutoWriteValue).IsTrue();
    }

    /// <summary>Verifies that a bulk write reports every variable that the controller rejects or does not know.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task BulkWrites_ReportRejectedAndUnknownVariablesAsync()
    {
        using var simulator = CreateSimulator();
        using var client = new TopicSender(false);
        var errors = new ValueRecorder<Exception>();
        using var writes = client.Raw.SubscribeABPlcTags(
            Topic,
            simulator,
            static payload => CreateValues(ParseValue(payload)),
            errors.Add);

        await client.SendAsync(Topic, LastValue);
        var reported = await errors.WaitForCountAsync(RejectedValue, Timeout);

        await Assert.That(reported.Count).IsEqualTo(RejectedValue);
        await Assert.That(reported[0].Message).Contains(RejectedVariable);
        await Assert.That(reported[0].Message).Contains(BadConnectionStatus.ToString(CultureInfo.InvariantCulture));
        await Assert.That(reported[1].Message).Contains(UnknownVariable);
        await Assert.That(simulator.GetTagValue(AcceptedPhysicalTag, 0)).IsEqualTo(LastValue);
    }

    /// <summary>Verifies that a logical-tag write reports every tag that was not written.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task LogicalWrites_ReportRejectedAndUnknownTagsAsync()
    {
        using var simulator = CreateSimulator();
        using var logicalTags = simulator.CreateLogicalTagClient();
        _ = logicalTags.CreateTag(AcceptedVariable, AcceptedPhysicalTag, nameof(Int32));
        _ = logicalTags.CreateTag(RejectedVariable, RejectedPhysicalTag, nameof(Int32));
        using var client = new TopicSender(false);
        var errors = new ValueRecorder<Exception>();
        using var writes = client.Raw.SubscribeABLogicalTags(
            Topic,
            logicalTags,
            static payload =>
            [
                new(RejectedVariable, ParseValue(payload), DateTimeOffset.UnixEpoch),
                new(AcceptedVariable, ParseValue(payload), DateTimeOffset.UnixEpoch),
                new(UnknownVariable, ParseValue(payload), DateTimeOffset.UnixEpoch),
            ],
            errors.Add);

        await client.SendAsync(Topic, LastValue);
        var reported = await errors.WaitForCountAsync(RejectedValue, Timeout);

        await Assert.That(reported.Count).IsEqualTo(RejectedValue);
        await Assert.That(reported[0].Message).Contains(RejectedVariable);
        await Assert.That(reported[1].Message).Contains(UnknownVariable);
        await Assert.That(simulator.GetTagValue(AcceptedPhysicalTag, 0)).IsEqualTo(LastValue);
    }

    /// <summary>Verifies that a bulk bridge without a callback traces its failures.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task BulkFailures_AreTracedWithoutCallbackAsync()
    {
        using var trace = TraceRecorder.Start();
        using var simulator = CreateSimulator();
        using var client = new TopicSender(false);
        var text = $"bulk failure {Guid.NewGuid()}";
        using var writes = client.Raw.SubscribeABPlcTags(Topic, simulator, _ => throw new FormatException(text));

        await client.SendAsync(Topic, FirstValue);

        await trace.WaitForTextAsync(text, Timeout);
    }

    /// <summary>Creates a controller that records writes and rejects one value.</summary>
    /// <param name="written">Receives the written values.</param>
    /// <returns>The controller.</returns>
    private static IABPlcRx CreatePlc(ValueRecorder<int> written)
    {
        var plc = Substitute.For<IABPlcRx>();
        _ = plc.WriteValueAsync(AcceptedVariable, Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var value = call.ArgAt<int>(1);
            if (value == RejectedValue)
            {
                throw new IOException("controller write failed");
            }

            written.Add(value);
            return Task.FromResult(TagOperationResult<int>.Success(value));
        });
        return plc;
    }

    /// <summary>Creates a simulator that rejects the next write to one tag.</summary>
    /// <returns>The simulator.</returns>
    private static ABPlcSimulator CreateSimulator()
    {
        const string group = "BridgeWrites";
        var simulator = new ABPlcSimulator(PlcType.LGX) { ScanEnabled = false };
        simulator.AddUpdateTagItem(AcceptedVariable, AcceptedPhysicalTag, group, 0);
        simulator.AddUpdateTagItem(RejectedVariable, RejectedPhysicalTag, group, 0);
        simulator.SetTagValue(AcceptedPhysicalTag, 0);
        simulator.SetTagValue(RejectedPhysicalTag, 0);
        _ = simulator.Read(AcceptedVariable);
        _ = simulator.Read(RejectedVariable);
        simulator.QueueFault(ABPlcSimulatorOperation.Write, BadConnectionStatus, 1, RejectedPhysicalTag);
        return simulator;
    }

    /// <summary>Creates the values of one bulk write.</summary>
    /// <param name="value">The value to write to every variable.</param>
    /// <returns>The values by variable.</returns>
    private static Dictionary<string, object?> CreateValues(int value) =>
        new() { [UnknownVariable] = value, [RejectedVariable] = value, [AcceptedVariable] = value };

    /// <summary>Converts a payload to a number.</summary>
    /// <param name="payload">The MQTT payload.</param>
    /// <returns>The number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ParseValue(string payload) => int.Parse(payload, CultureInfo.InvariantCulture);

    /// <summary>Sends every payload in order.</summary>
    /// <param name="client">The client that delivers the payloads.</param>
    /// <returns>A task that completes when every payload was handled.</returns>
    private static async Task SendAllAsync(TopicSender client)
    {
        await client.SendAsync(Topic, FirstValue);
        await client.SendAsync(Topic, MalformedPayload);
        await client.SendAsync(Topic, RejectedValue);
        await client.SendAsync(Topic, LastValue);
    }

    /// <summary>Provides one value and runs an action when the driver reads it.</summary>
    /// <param name="variable">The variable.</param>
    /// <param name="content">The value.</param>
    /// <param name="onRead">Runs before the value is returned.</param>
    private sealed class CallbackValues(string variable, object? content, Func<Task> onRead) : IReadOnlyDictionary<string, object?>
    {
        /// <inheritdoc/>
        public IEnumerable<string> Keys => [variable];

        /// <inheritdoc/>
        public IEnumerable<object?> Values => [content];

        /// <inheritdoc/>
        public int Count => 1;

        /// <inheritdoc/>
        public object? this[string key]
        {
            get
            {
                _ = onRead();
                return content;
            }
        }

        /// <inheritdoc/>
        public bool ContainsKey(string key) => key == variable;

        /// <inheritdoc/>
        public bool TryGetValue(string key, out object? value)
        {
            value = content;
            return key == variable;
        }

        /// <inheritdoc/>
        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
        {
            yield return new(variable, content);
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
