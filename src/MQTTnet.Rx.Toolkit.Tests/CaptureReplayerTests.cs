// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the order, the pauses and the failures of a replay.</summary>
public sealed class CaptureReplayerTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The prefix of replayed topics.</summary>
    private const string Prefix = "replay/";

    /// <summary>Limits the wait for the replay.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Checks that the pauses follow the original times and the selected speed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ReplayKeepsScaledPausesAsync()
    {
        const int speed = 2;
        using var timeout = new CancellationTokenSource(Limit);
        var clock = new ManualTimeProvider();
        await using var session = new FakeToolkitSession();
        using var reports = new Recording<ReplayProgress>();
        var start = Create("1", TimeSpan.Zero);
        var next = Create("2", TimeSpan.FromSeconds(speed));
        var late = Create("3", TimeSpan.FromSeconds(speed));
        var replay = new CaptureReplayer(session, clock).RunAsync([start, next, late], CreateOptions(speed), reports.Add, timeout.Token);
        await clock.WaitForTimerAsync(TimeSpan.FromSeconds(1), timeout.Token);
        await Assert.That(session.Published.Items).Count().IsEqualTo(1);
        await Assert.That(reports.Last).IsEqualTo(new(1, 0, 1 + 1 + 1, TimeSpan.FromSeconds(1), string.Empty));
        clock.Advance(TimeSpan.FromSeconds(1));
        var result = await replay.WaitAsync(timeout.Token);
        await Assert.That(result).IsEqualTo(new(1 + 1 + 1, 0, 1 + 1 + 1, TimeSpan.Zero, string.Empty));
        await Assert.That(session.Calls.Items).IsEquivalentTo([$"Publish {Prefix}{Topic}", $"Publish {Prefix}{Topic}", $"Publish {Prefix}{Topic}"]);
        await Assert.That(session.Published.Last.ConvertPayloadToString()).IsEqualTo("3");
    }

    /// <summary>Checks that a single failure is counted and that a series of failures ends the replay.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailuresAreCountedAsync()
    {
        await using var session = new FakeToolkitSession();
        var remaining = 1;
        session.OnCall = (_, _) =>
        {
            remaining--;
            return remaining >= 0 ? Task.FromException(new InvalidOperationException("Refused.")) : Task.CompletedTask;
        };
        var replayer = new CaptureReplayer(session, TimeProvider.System);
        var message = Create("1", TimeSpan.Zero);
        var result = await replayer.RunAsync([message, message], CreateOptions(double.PositiveInfinity), static _ => { }, CancellationToken.None);
        await Assert.That(result).IsEqualTo(new(1, 1, 1 + 1, TimeSpan.Zero, "Refused."));
        remaining = int.MaxValue;
        using var reports = new Recording<ReplayProgress>();
        var messages = new StoredMessage[CaptureReplayer.MaximumFailures + 1];
        Array.Fill(messages, message);
        await Assert.That(() => replayer.RunAsync(messages, CreateOptions(1), reports.Add, CancellationToken.None))
            .Throws<InvalidOperationException>().WithMessage("10 messages in a row could not be published. Refused.");
        await Assert.That(reports.Items).Count().IsEqualTo(CaptureReplayer.MaximumFailures);
    }

    /// <summary>Checks that a stopped replay publishes nothing more.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CancelledReplayStopsAsync()
    {
        await using var session = new FakeToolkitSession();
        using var cancellation = new CancellationTokenSource();
        var replayer = new CaptureReplayer(session, TimeProvider.System);
        var message = Create("1", TimeSpan.Zero);
        await Assert.That(() => replayer.RunAsync([message, message], CreateOptions(1), progress => Cancel(progress.Sent == 1), cancellation.Token))
            .Throws<OperationCanceledException>();
        await Assert.That(session.Published.Items).Count().IsEqualTo(1);

        void Cancel(bool isDue)
        {
            if (isDue)
            {
                cancellation.Cancel();
            }
        }
    }

    /// <summary>Checks that a failure caused by a stop is not counted.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task StopDuringPublishEndsReplayAsync()
    {
        await using var session = new FakeToolkitSession();
        using var cancellation = new CancellationTokenSource();
        session.OnCall = async (_, _) =>
        {
            await cancellation.CancelAsync();
            throw new InvalidOperationException("Closed.");
        };
        await Assert.That(() => new CaptureReplayer(session, TimeProvider.System)
            .RunAsync([Create("1", TimeSpan.Zero)], CreateOptions(1), static _ => { }, cancellation.Token)).Throws<InvalidOperationException>().WithMessage("Closed.");
    }

    /// <summary>Checks which properties are replayed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PropertiesDependOnProtocolVersionAsync()
    {
        var message = MessageSamples.CreateComplete(Topic, "1"u8.ToArray());
        var latest = CapturedMessageConverter.Convert(message, CreateOptions(1));
        await Assert.That(latest.Topic).IsEqualTo(Prefix + Topic);
        await Assert.That(latest.QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
        await Assert.That(latest.Retain).IsTrue();
        await Assert.That(latest.Dup).IsFalse();
        await Assert.That(latest.TopicAlias).IsEqualTo((ushort)0);
        await Assert.That(latest.SubscriptionIdentifiers).IsNull();
        await Assert.That(latest.PayloadFormatIndicator).IsEqualTo(MqttPayloadFormatIndicator.CharacterData);
        await Assert.That(latest.ContentType).IsEqualTo(MessageSamples.TextType);
        await Assert.That(latest.ResponseTopic).IsEqualTo(MessageSamples.ResponseTopic);
        await Assert.That(latest.CorrelationData).IsEquivalentTo(message.CorrelationData!);
        await Assert.That(latest.MessageExpiryInterval).IsEqualTo(MessageSamples.Expiry);
        await Assert.That(latest.UserProperties).Count().IsEqualTo(1 + 1);
        var older = CapturedMessageConverter.Convert(message, new(1, string.Empty, false, MqttProtocolVersion.V311));
        await Assert.That(older.Topic).IsEqualTo(Topic);
        await Assert.That(older.Retain).IsFalse();
        await Assert.That(older.ContentType).IsNull();
        await Assert.That(older.UserProperties).IsNull();
    }

    /// <summary>Creates a captured message.</summary>
    /// <param name="payload">The payload text.</param>
    /// <param name="offset">The time after the first message.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static StoredMessage Create(string payload, TimeSpan offset) =>
        new(1, MessageSamples.FromClient(MessageSamples.Create(Topic, payload) with { Timestamp = MessageSamples.Time + offset }));

    /// <summary>Creates replay options.</summary>
    /// <param name="speed">The speed.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ReplayOptions CreateOptions(double speed) => new(speed, Prefix, true, MqttProtocolVersion.V500);
}
