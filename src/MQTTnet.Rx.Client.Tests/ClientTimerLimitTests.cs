// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using ReactiveUI.Primitives;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that clients accept durations that no timer supports.</summary>
public sealed class ClientTimerLimitTests
{
    /// <summary>The topic of the tests.</summary>
    private const string Topic = "timer/client";

    /// <summary>The number of connections of a client that connects again.</summary>
    private const int RestoredConnectCount = 2;

    /// <summary>The longest time to wait for a result.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>An endless timeout does not fail the connection or a subscription.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EndlessTimeout_IsAcceptedByRequestsOfTheClientAsync()
    {
        using var client = new ScriptedMqttClient();

        await ConnectAsync(client);
        await MqttTopicSubscriptions.SubscribeAsync(
            client,
            new() { TopicFilters = [new() { Topic = Topic }] },
            TimeProvider.System,
            CancellationToken.None);

        await Assert.That(client.IsConnected).IsTrue();
        await Assert.That(client.SubscribeRequests).HasSingleItem();
    }

    /// <summary>An endless timeout does not fail a request.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EndlessTimeout_IsAcceptedByARequestAsync()
    {
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        client.PublishHandler = async (message, _) =>
        {
            var answer = new MqttApplicationMessageBuilder()
                .WithTopic(message.ResponseTopic)
                .WithPayload("answer")
                .WithCorrelationData(message.CorrelationData)
                .Build();
            await client.RaiseApplicationMessageReceivedAsync(new("broker", answer, new(), static (_, _) => Task.CompletedTask));
            return new(null, MqttClientPublishReasonCode.Success, string.Empty, []);
        };

        var response = await client
            .Request(new() { Topic = Topic }, new() { Timeout = TimeSpan.MaxValue })
            .FirstAsync(OperationTimeout);

        await Assert.That(response.ConvertPayloadToString()).IsEqualTo("answer");
    }

    /// <summary>An endless delay does not end the attempts to restore a connection.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EndlessReconnectDelay_IsWaitedForAsync()
    {
        // This clock ends every wait at once and records the requested duration.
        var clock = new RecordingTimeProvider();
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        var recorder = new SignalRecorder<IMqttClient>();
        using var subscription = Signal.Emit<IMqttClient>(client)
            .WithAutoReconnect(MqttReconnectPolicy.Fixed(TimeSpan.MaxValue, 1), clock)
            .Subscribe(recorder);
        _ = await recorder.NextAsync();

        await client.DropConnectionAsync(true);

        await Assert.That(await recorder.NextAsync()).IsSameReferenceAs(client);
        await Assert.That(client.ConnectCount).IsEqualTo(RestoredConnectCount);
        await Assert.That(clock.GetDelays()).StartsWith($"{TimerLimits.Limit(TimeSpan.MaxValue)}");
    }

    /// <summary>A client that another caller has connected in the meantime is not connected again.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ClientConnectedInTheMeantime_IsNotConnectedAgainAsync()
    {
        using var client = Substitute.For<IMqttClient>();
        _ = client.IsConnected.Returns(false, true);

        await MqttClientConnector.EnsureConnectedAsync(client, CreateOptions(), CancellationToken.None);

        _ = await client.DidNotReceive().ConnectAsync(Arg.Any<MqttClientOptions>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Connects a client without a time limit.</summary>
    /// <param name="client">The client.</param>
    /// <returns>A task that completes when the client is connected.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task ConnectAsync(ScriptedMqttClient client) =>
        MqttClientConnector.EnsureConnectedAsync(client, CreateOptions(), CancellationToken.None);

    /// <summary>Creates options without a time limit.</summary>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptions CreateOptions() =>
        new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1").WithTimeout(TimeSpan.MaxValue).Build();
}
