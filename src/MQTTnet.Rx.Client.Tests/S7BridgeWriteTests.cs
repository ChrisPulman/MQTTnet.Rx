// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using IoT.Driver.S7PlcRx.Reactive;
using IoT.Driver.S7PlcRx.Reactive.LogicalTags;
using MQTTnet.Rx.S7Plc.Reactive;
#else
using IoT.Driver.S7PlcRx;
using IoT.Driver.S7PlcRx.LogicalTags;
using MQTTnet.Rx.S7Plc;
#endif
using IoT.Driver.Core;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that MQTT-to-S7 writes survive failures and report them.</summary>
public sealed class S7BridgeWriteTests
{
    /// <summary>The MQTT topic that carries the values to write.</summary>
    private const string Topic = "s7/writes";

    /// <summary>A logical tag that does not exist.</summary>
    private const string UnknownTag = "Unknown";

    /// <summary>The address of the accepted tag.</summary>
    private const string TagAddress = "DB1.DBD0";

    /// <summary>A tag that holds a 16-bit number.</summary>
    private const string NarrowTag = "Narrow";

    /// <summary>A payload that is not a number.</summary>
    private const string MalformedPayload = "abc";

    /// <summary>The first value to write.</summary>
    private const int FirstValue = 1;

    /// <summary>The number of values in a batch that the driver ignores.</summary>
    private const int IgnoredCount = 2;

    /// <summary>The value that the controller rejects.</summary>
    private const int RejectedValue = 2;

    /// <summary>The last value to write.</summary>
    private const int LastValue = 3;

    /// <summary>The longest wait for an expected event.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The tag that accepts writes.</summary>
    private static readonly LogicalTagKey<int> AcceptedTag = new("Accepted");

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
        using var plc = CreatePlc(written);
        using var writes = clientKind switch
        {
            BridgeClientKind.Standard => client.Raw.SubscribeS7PlcTag(Topic, AcceptedTag, plc, ParseValue),
            BridgeClientKind.Resilient => client.Resilient.SubscribeS7PlcTag(Topic, AcceptedTag, plc, ParseValue),
            BridgeClientKind.AsynchronousStandard => client.AsynchronousRaw.SubscribeS7PlcTag(Topic, AcceptedTag, plc, ParseValue),
            _ => client.AsynchronousResilient.SubscribeS7PlcTag(Topic, AcceptedTag, plc, ParseValue),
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
        using var plc = CreatePlc(written);
        using var writes = clientKind switch
        {
            BridgeClientKind.Standard => client.Raw.SubscribeS7PlcTag(Topic, AcceptedTag, plc, ParseValue, errors.Add),
            BridgeClientKind.Resilient => client.Resilient.SubscribeS7PlcTag(Topic, AcceptedTag, plc, ParseValue, errors.Add),
            BridgeClientKind.AsynchronousStandard => client.AsynchronousRaw.SubscribeS7PlcTag(Topic, AcceptedTag, plc, ParseValue, errors.Add),
            _ => client.AsynchronousResilient.SubscribeS7PlcTag(Topic, AcceptedTag, plc, ParseValue, errors.Add),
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
        using var plc = Substitute.For<IRxS7>();
        using var client = new TopicSender(false);
        var text = $"tag failure {Guid.NewGuid()}";
        Action<Exception>? onError = useCallback ? _ => throw new InvalidOperationException(text) : null;
        Func<string, int> payloadFactory = _ => throw new FormatException(text);
        using var writes = client.Raw.SubscribeS7PlcTag(Topic, AcceptedTag, plc, payloadFactory, onError);

        await client.SendAsync(Topic, FirstValue);

        await trace.WaitForTextAsync(useCallback ? $"{nameof(InvalidOperationException)}: {text}" : text, Timeout);
    }

    /// <summary>Verifies that a tag write that the driver ignores is reported.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task IgnoredTagWrites_AreReportedAsync()
    {
        var written = new ValueRecorder<int>();
        using var plc = CreatePlc(written);
        using var client = new TopicSender(BridgeClientKind.Standard);
        var errors = new ValueRecorder<Exception>();
        using var unknown = client.Raw.SubscribeS7PlcTag(Topic, new(UnknownTag), plc, ParseValue, errors.Add);
        using var mismatched = client.Raw.SubscribeS7PlcTag<long>(
            Topic,
            new(AcceptedTag.Name),
            plc,
            static payload => ParseValue(payload),
            errors.Add);
        using var missing = client.Raw.SubscribeS7PlcTag<object?>(Topic, new(AcceptedTag.Name), plc, static _ => null, errors.Add);

        await client.SendAsync(Topic, FirstValue);

        await Assert.That(errors.Values.Count).IsEqualTo(LastValue);
        await Assert.That(errors.Values[0].Message).Contains(UnknownTag);
        await Assert.That(errors.Values[1].Message).Contains(typeof(int).FullName!);
        await Assert.That(errors.Values[RejectedValue].Message).Contains(AcceptedTag.Name);
        await Assert.That(written.Values).IsEmpty();
    }

    /// <summary>Verifies that a batch write reports the values that the driver ignores and writes the others.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task IgnoredBatchWrites_AreReportedAndOthersAreWrittenAsync()
    {
        var written = new ValueRecorder<int>();
        using var plc = CreatePlc(written);
        plc.TagList.Add(new(NarrowTag, TagAddress, typeof(short)));
        using var client = new TopicSender(BridgeClientKind.Standard);
        var errors = new ValueRecorder<Exception>();
        using var writes = client.Raw.SubscribeS7PlcTags(
            Topic,
            plc,
            static payload => CreateBatch(ParseValue(payload), UnknownTag, NarrowTag, AcceptedTag.Name),
            errors.Add,
            CancellationToken.None);

        await client.SendAsync(Topic, FirstValue);
        var reported = await errors.WaitForCountAsync(IgnoredCount, Timeout);

        await Assert.That(reported.Count).IsEqualTo(IgnoredCount);
        await Assert.That(reported[0].Message).Contains(UnknownTag);
        await Assert.That(reported[1].Message).Contains(NarrowTag);
        await Assert.That(written.Values).IsEquivalentTo([FirstValue]);
    }

    /// <summary>Verifies that a batch write reports a tag without a value.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task MissingBatchValue_IsReportedAsync()
    {
        using var plc = CreatePlc(new());
        using var client = new TopicSender(BridgeClientKind.Standard);
        var errors = new ValueRecorder<Exception>();
        using var writes = client.Raw.SubscribeS7PlcTags(
            Topic,
            plc,
            static _ => new Dictionary<string, object?> { [AcceptedTag.Name] = null },
            errors.Add,
            CancellationToken.None);

        await client.SendAsync(Topic, FirstValue);
        var reported = await errors.WaitForCountAsync(1, Timeout);

        await Assert.That(reported[0].Message).Contains(AcceptedTag.Name);
    }

    /// <summary>Verifies that a slow PLC does not hold up the messages of the MQTT client.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task BatchWrite_DoesNotBlockTheReceiveCallbackAsync()
    {
        using var finish = new ManualResetEventSlim();
        var written = new ValueRecorder<int>();
        using var plc = Substitute.For<IRxS7>();
        _ = plc.TagList.Returns([new(AcceptedTag.Name, TagAddress, typeof(int))]);
        plc.When(static target => target.Value(AcceptedTag.Name, Arg.Any<int>())).Do(call =>
        {
            finish.Wait();
            written.Add(call.ArgAt<int>(1));
        });
        using var client = new TopicSender(BridgeClientKind.Standard);
        using var writes = client.Raw.SubscribeS7PlcTags(
            Topic,
            plc,
            static payload => new Dictionary<string, int> { [AcceptedTag.Name] = ParseValue(payload) },
            CancellationToken.None);

        var received = Task.Run(() => client.SendAsync(Topic, FirstValue));
        try
        {
            await received.WaitAsync(Timeout);
        }
        finally
        {
            finish.Set();
        }

        await Assert.That(await written.WaitForCountAsync(1, Timeout)).IsEquivalentTo([FirstValue]);
    }

    /// <summary>Verifies that a logical-tag write reports every tag that was not written.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task LogicalWrites_ReportFailedTagsAsync()
    {
        var written = new ValueRecorder<int>();
        using var plc = CreatePlc(written);
        using var logicalTags = new S7LogicalTagClient(plc, new LogicalTagCatalog(), TimeProvider.System);
        logicalTags.RegisterTag(new(AcceptedTag.Name, TagAddress, nameof(Int32)));
        using var client = new TopicSender(false);
        var errors = new ValueRecorder<Exception>();
        using var writes = client.Raw.SubscribeS7LogicalTags(
            Topic,
            logicalTags,
            static payload =>
            [
                new(AcceptedTag.Name, payload, DateTimeOffset.UnixEpoch),
                new(UnknownTag, ParseValue(payload), DateTimeOffset.UnixEpoch),
            ],
            errors.Add,
            CancellationToken.None);

        await client.SendAsync(Topic, LastValue);
        var reported = await errors.WaitForCountAsync(1, Timeout);

        await Assert.That(reported[0].Message).Contains(UnknownTag);
        await Assert.That(reported.Count).IsEqualTo(1);
        await Assert.That(written.Values).IsEquivalentTo([LastValue]);
    }

    /// <summary>Verifies that a batch bridge without a callback traces its failures.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task BatchFailures_AreTracedWithoutCallbackAsync()
    {
        using var trace = TraceRecorder.Start();
        using var plc = Substitute.For<IRxS7>();
        using var client = new TopicSender(false);
        var text = $"batch failure {Guid.NewGuid()}";
        Func<string, IReadOnlyDictionary<string, int>> payloadParser = _ => throw new FormatException(text);
        using var writes = client.Raw.SubscribeS7PlcTags(Topic, plc, payloadParser, CancellationToken.None);

        await client.SendAsync(Topic, FirstValue);

        await trace.WaitForTextAsync(text, Timeout);
    }

    /// <summary>Creates a controller that records writes and rejects one value.</summary>
    /// <param name="written">Receives the written values.</param>
    /// <returns>The controller.</returns>
    private static IRxS7 CreatePlc(ValueRecorder<int> written)
    {
        var plc = Substitute.For<IRxS7>();
        _ = plc.TagList.Returns([new(AcceptedTag.Name, TagAddress, typeof(int))]);
        plc.When(static target => target.Value(AcceptedTag.Name, Arg.Any<int>())).Do(call =>
        {
            var value = call.ArgAt<int>(1);
            if (value == RejectedValue)
            {
                throw new IOException("controller write failed");
            }

            written.Add(value);
        });
        return plc;
    }

    /// <summary>Creates a batch that writes one value to several tags.</summary>
    /// <param name="value">The value.</param>
    /// <param name="names">The tag names.</param>
    /// <returns>The values by tag name.</returns>
    private static Dictionary<string, int> CreateBatch(int value, params string[] names)
    {
        var values = new Dictionary<string, int>();
        foreach (var name in names)
        {
            values[name] = value;
        }

        return values;
    }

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
}
