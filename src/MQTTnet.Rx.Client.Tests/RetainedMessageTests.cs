// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies operations for retained messages.</summary>
public sealed class RetainedMessageTests
{
    /// <summary>The topic of a retained message.</summary>
    private const string Topic = "settings/limit";

    /// <summary>A filter that matches the topic.</summary>
    private const string Filter = "settings/#";

    /// <summary>The number of retained messages that match the filter.</summary>
    private const int MatchingMessages = 2;

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The quiet period.</summary>
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(1);

    /// <summary>A quiet period in which a busy machine delivers a message.</summary>
    private static readonly TimeSpan LivePeriod = TimeSpan.FromSeconds(4);

    /// <summary>A time that is shorter than the quiet period, unless it passes twice.</summary>
    private static readonly TimeSpan PartialPeriod = TimeSpan.FromMilliseconds(500);

    /// <summary>Verifies retained messages are read from a broker and removed from it.</summary>
    /// <param name="surface">The way to call the operations.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(ClientSurface.Client)]
    [Arguments(ClientSurface.AsyncClient)]
    [Arguments(ClientSurface.Sequence)]
    [Arguments(ClientSurface.AsyncSequence)]
    public async Task ReadsAndClearsRetainedMessagesAsync(ClientSurface surface)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        _ = await broker.ProbeClient.PublishStringAsync(Topic, "7", MqttQualityOfServiceLevel.AtLeastOnce, true);
        var before = await Read(broker.BridgeClient, surface, LivePeriod).FirstAsync(Timeout);
        var cleared = await Clear(broker.BridgeClient, surface).FirstAsync(Timeout);
        var after = await Read(broker.BridgeClient, surface, QuietPeriod).FirstAsync(Timeout);

        await Assert.That(before.Count).IsEqualTo(1);
        await Assert.That(before[0].Topic).IsEqualTo(Topic);
        await Assert.That(before[0].ConvertPayloadToString()).IsEqualTo("7");
        await Assert.That(cleared.IsSuccess).IsTrue();
        await Assert.That(after).IsEmpty();
    }

    /// <summary>Verifies each retained message restarts the quiet period and other messages are ignored.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task QuietPeriodRestartsWithEachMessageAsync(bool asynchronous)
    {
        using var clock = new AdvanceableTimeProvider();
        using var client = new ScriptedMqttClient();
        client.SubscribeHandler = async (_, _) =>
        {
            await client.RaiseApplicationMessageReceivedAsync(Receive("settings/early", true));
            return new(0, [], string.Empty, []);
        };
        var read = (asynchronous
            ? client.ObserveGetRetainedMessages(Filter, QuietPeriod, clock).ToObservable()
            : client.GetRetainedMessages(Filter, QuietPeriod, clock)).FirstAsync(Timeout);
        await clock.WaitForTimerAsync(Timeout);
        clock.Advance(PartialPeriod);
        await client.RaiseApplicationMessageReceivedAsync(Receive(Topic, true));
        clock.Advance(PartialPeriod);
        await client.RaiseApplicationMessageReceivedAsync(Receive("settings/live", false));
        await client.RaiseApplicationMessageReceivedAsync(Receive("other", true));
        await Assert.That(read.IsCompleted).IsFalse();
        clock.Advance(PartialPeriod);
        var messages = await read;

        await Assert.That(messages.Count).IsEqualTo(MatchingMessages);
        await Assert.That(messages[0].Topic).IsEqualTo("settings/early");
        await Assert.That(messages[1].Topic).IsEqualTo(Topic);
        await Assert.That(client.UnsubscribeRequests[0].TopicFilters[0]).IsEqualTo(Filter);
    }

    /// <summary>Verifies a lost connection is reported instead of an incomplete list.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LostConnectionFailsReadAsync()
    {
        using var clock = new AdvanceableTimeProvider();
        using var client = new ScriptedMqttClient();
        var read = client.GetRetainedMessages(Filter, QuietPeriod, clock).FirstAsync(Timeout);
        await clock.WaitForTimerAsync(Timeout);
        await client.RaiseDisconnectedAsync();

        await Assert.That(async () => await read).Throws<MqttCommunicationException>();
        await Assert.That(client.UnsubscribeRequests.Count).IsEqualTo(1);
    }

    /// <summary>Verifies invalid arguments are rejected.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectsInvalidArgumentsAsync()
    {
        using var client = new ScriptedMqttClient();
        IMqttClient missing = null!;

        await Assert.That(() => client.ClearRetainedMessage(Filter)).Throws<MqttProtocolViolationException>();
        await Assert.That(() => client.ObserveClearRetainedMessage(Filter)).Throws<MqttProtocolViolationException>();
        await Assert.That(() => missing.ClearRetainedMessage(Topic)).Throws<ArgumentNullException>();
        await Assert.That(() => missing.ObserveClearRetainedMessage(Topic)).Throws<ArgumentNullException>();
        await Assert.That(() => missing.GetRetainedMessages(Topic, QuietPeriod)).Throws<ArgumentNullException>();
        await Assert.That(() => client.GetRetainedMessages(Topic, TimeSpan.Zero)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => client.ObserveGetRetainedMessages(Topic, QuietPeriod, null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Reads retained messages in one of the supported ways.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="surface">The way to call the operation.</param>
    /// <param name="quietPeriod">The quiet period.</param>
    /// <returns>The retained messages.</returns>
    private static IObservable<IReadOnlyList<MqttApplicationMessage>> Read(IMqttClient client, ClientSurface surface, TimeSpan quietPeriod) => surface switch
    {
        ClientSurface.Client => client.GetRetainedMessages(Filter, quietPeriod),
        ClientSurface.AsyncClient => client.ObserveGetRetainedMessages(Filter, quietPeriod).ToObservable(),
        ClientSurface.Sequence => Signal.Emit(client).GetRetainedMessages(Filter, quietPeriod),
        _ => Signal.Emit(client).ToSignal().GetRetainedMessages(Filter, quietPeriod).ToObservable(),
    };

    /// <summary>Clears a retained message in one of the supported ways.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="surface">The way to call the operation.</param>
    /// <returns>The answer of the broker.</returns>
    private static IObservable<MqttClientPublishResult> Clear(IMqttClient client, ClientSurface surface) => surface switch
    {
        ClientSurface.Client => client.ClearRetainedMessage(Topic),
        ClientSurface.AsyncClient => client.ObserveClearRetainedMessage(Topic).ToObservable(),
        ClientSurface.Sequence => Signal.Emit(client).ClearRetainedMessage(Topic),
        _ => Signal.Emit(client).ToSignal().ClearRetainedMessage(Topic).ToObservable(),
    };

    /// <summary>Creates a received message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="retain">Whether the broker marks the message as retained.</param>
    /// <returns>The received message.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessageReceivedEventArgs Receive(string topic, bool retain) =>
        new("client", new() { Topic = topic, Retain = retain }, new(), null);
}
