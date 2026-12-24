// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the files written and read by the message history.</summary>
public sealed class MessageCaptureTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The file name used by the tests.</summary>
    private const string FileName = "traffic.jsonl";

    /// <summary>Checks that a message survives an export and an import, except for its secrets.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CaptureKeepsMessageAsync()
    {
        var full = MessageSamples.FromBroker(MessageSamples.CreateComplete(Topic, "Wärme \"20\""u8.ToArray()));
        var binary = MessageSamples.FromClient(MessageSamples.Create("plant/binary", [0xFF, 0x00], static message => message.CorrelationData = []));
        var text = await WriteAsync([new(1, full), new(1, binary)]);
        await Assert.That(text).Contains("Wärme");
        await Assert.That(text).DoesNotContain(MessageSamples.Secret);
        await Assert.That(text).DoesNotContain("operator");
        var capture = await ReadAsync(text, MessageStore.MaximumCapacity, MessageStore.DefaultMaximumBytes);
        await Assert.That(capture).IsEqualTo(new(FileName, capture.Messages, 0, string.Empty, true));
        await Assert.That(capture.Messages).Count().IsEqualTo(1 + 1);
        var first = capture.Messages[0];
        await Assert.That(first.Client).IsEqualTo("press-7");
        await Assert.That(first.Origin).IsEqualTo(MessageOrigin.Broker);
        await Assert.That(first.Message.Timestamp).IsEqualTo(MessageSamples.Time);
        await Assert.That(first.Message.Topic).IsEqualTo(Topic);
        await Assert.That(first.Message.Payload).IsEqualTo(full.Message.Payload);
        await Assert.That(first.Message.QualityOfService).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
        await Assert.That(first.Message.Retain).IsTrue();
        await Assert.That(first.Message.Dup).IsTrue();
        await Assert.That(first.Message.PayloadFormatIndicator).IsEqualTo(MqttPayloadFormatIndicator.CharacterData);
        await Assert.That(first.Message.ContentType).IsEqualTo(MessageSamples.TextType);
        await Assert.That(first.Message.ResponseTopic).IsEqualTo(MessageSamples.ResponseTopic);
        await Assert.That(first.Message.CorrelationDataHex).IsEqualTo(full.Message.CorrelationDataHex);
        await Assert.That(first.Message.MessageExpiryInterval).IsEqualTo(MessageSamples.Expiry);
        await Assert.That(first.Message.UserProperties[0].Value).IsEqualTo("north");
        await Assert.That(first.Message.UserProperties[1].Value).IsEqualTo(SecretMask.Mask);
        var second = capture.Messages[1];
        await Assert.That(second.Origin).IsEqualTo(MessageOrigin.Client);
        await Assert.That(second.Client).IsEmpty();
        await Assert.That(second.Message.RawPayload).IsEquivalentTo(binary.Message.RawPayload);
        await Assert.That(second.Message.UserProperties).IsEmpty();
    }

    /// <summary>Checks that broken lines are counted, that the first one is explained and that the messages are sorted by time.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BrokenLinesAreSkippedAsync()
    {
        const string text = """
            {"time":"2026-01-01T00:00:02Z","topic":"b"}

            {"time":"2026-01-01T00:00:01Z","topic":"a","payload":"1"}
            {"time":"2026-01-01T00:00:01Z","topic":"a","userProperties":[{}]}
            {"time":"2026-01-01T00:00:01Z","topic":"a","qos":3}
            {"time":"2026-01-01T00:00:01Z"}
            {"topic":"a"}
            {"time":1,"topic":"a"}
            {"time":"2026-01-01T00:00:01Z","topic":"a","payloadBase64":"?"}
            []
            not JSON
            """;
        const int broken = 7;
        var capture = await ReadAsync(text, MessageStore.MaximumCapacity, MessageStore.DefaultMaximumBytes);
        await Assert.That(capture.SkippedLines).IsEqualTo(broken);
        await Assert.That(capture.FirstProblem).IsEqualTo("Line 5: 3 is not a valid quality of service.");
        await Assert.That(capture.IsComplete).IsTrue();
        List<string> topics = [];
        foreach (var message in capture.Messages)
        {
            topics.Add(message.Message.Topic);
        }

        await Assert.That(topics).IsEquivalentTo(["a", "a", "b"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(capture.Messages[0].Message.Payload).IsEqualTo("1");
        await Assert.That(capture.Messages[1].Message.UserProperties[0].Name).IsEmpty();
    }

    /// <summary>Checks that a capture cannot fill the memory.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CaptureHasLimitsAsync()
    {
        var text = await WriteAsync([MessageSamples.Store(Topic, "1"), MessageSamples.Store(Topic, "2"), MessageSamples.Store(Topic, "3")]);
        var byCount = await ReadAsync(text, 1, MessageStore.DefaultMaximumBytes);
        await Assert.That(byCount.Messages).Count().IsEqualTo(1);
        await Assert.That(byCount.IsComplete).IsFalse();
        var bySize = await ReadAsync(text, MessageStore.MaximumCapacity, 1);
        await Assert.That(bySize.Messages).Count().IsEqualTo(1);
        await Assert.That(bySize.IsComplete).IsFalse();
        await using var huge = new HugeStream();
        await Assert.That(() => CaptureReader.ReadAsync(FileName, huge, 1, 1, CancellationToken.None))
            .Throws<InvalidDataException>().WithMessage("traffic.jsonl is larger than 512 MB.");
        await using var pipe = new PipeStream(Encoding.UTF8.GetBytes(text));
        var piped = await CaptureReader.ReadAsync(FileName, pipe, MessageStore.MaximumCapacity, MessageStore.DefaultMaximumBytes, CancellationToken.None);
        await Assert.That(piped.IsComplete).IsTrue();
    }

    /// <summary>Checks the table for spreadsheets.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TableListsMessagesAsync()
    {
        var full = MessageSamples.FromBroker(MessageSamples.CreateComplete(Topic, "=1+1"u8.ToArray()));
        await using var stream = new MemoryStream();
        await CsvExport.WriteAsync(stream, [new(1, full), MessageSamples.Store(Topic, "on,1")], CancellationToken.None);
        var bytes = stream.ToArray();
        await Assert.That(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble)).IsTrue();
        await Assert.That(Encoding.UTF8.GetString(bytes.AsSpan(Encoding.UTF8.Preamble.Length))).IsEqualTo(
            CsvExport.Header + "\r\n"
            + "2026-01-01T00:00:00.000+00:00,Broker,press-7,plant/value,2,true,true,4,Utf8Text,text/plain,plant/reply,ABCD,\"site=north; X-Access-Token=***\",'=1+1\r\n"
            + "2026-01-01T00:00:00.000+00:00,Client,,plant/value,0,false,false,4,Utf8Text,,,,,\"on,1\"\r\n");
    }

    /// <summary>Checks that a spreadsheet cannot run a payload as a formula.</summary>
    /// <param name="value">The payload.</param>
    /// <param name="cell">The expected cell.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("", "")]
    [Arguments("text", "text")]
    [Arguments("-12.5", "-12.5")]
    [Arguments("+3e2", "+3e2")]
    [Arguments("-2+3", "'-2+3")]
    [Arguments("+Infinity", "'+Infinity")]
    [Arguments("@SUM(A1)", "'@SUM(A1)")]
    [Arguments("=cmd|' /C calc'!A0", "'=cmd|' /C calc'!A0")]
    [Arguments("\t=1", "\"'\t=1\"")]
    [Arguments("＝1", "'＝1")]
    [Arguments("a;=1", "\"a;=1\"")]
    [Arguments("say \"hi\"\n", "\"say \"\"hi\"\"\n\"")]
    public async Task FormulasAreDisabledAsync(string value, string cell) => await Assert.That(CsvExport.FormatCell(value)).IsEqualTo(cell);

    /// <summary>Reads a capture from a text.</summary>
    /// <param name="text">The file content.</param>
    /// <param name="maximumMessages">The largest number of messages.</param>
    /// <param name="maximumBytes">The memory limit.</param>
    /// <returns>The capture.</returns>
    private static async Task<MessageCapture> ReadAsync(string text, int maximumMessages, long maximumBytes)
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return await CaptureReader.ReadAsync(FileName, stream, maximumMessages, maximumBytes, CancellationToken.None);
    }

    /// <summary>Writes a capture into a text.</summary>
    /// <param name="messages">The messages.</param>
    /// <returns>The file content.</returns>
    private static async Task<string> WriteAsync(StoredMessage[] messages)
    {
        await using var stream = new MemoryStream();
        await CaptureWriter.WriteAsync(stream, messages, CancellationToken.None);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>A stream that reports a huge length.</summary>
    private sealed class HugeStream : MemoryStream
    {
        /// <inheritdoc/>
        public override long Length => CaptureReader.MaximumFileBytes + 1;
    }

    /// <summary>A stream without a known length.</summary>
    /// <param name="content">The content.</param>
    private sealed class PipeStream(byte[] content) : MemoryStream(content)
    {
        /// <inheritdoc/>
        public override bool CanSeek => false;

        /// <inheritdoc/>
        public override long Length
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => throw new NotSupportedException();
        }
    }
}
