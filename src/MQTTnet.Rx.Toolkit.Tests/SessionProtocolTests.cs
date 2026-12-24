// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Text;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Server.EnhancedAuthentication;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies MQTT 5 exchanges and connection failures between the session and a broker.</summary>
public sealed class SessionProtocolTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The authentication method used by the tests.</summary>
    private const string Method = "PLANT-CHALLENGE";

    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The initial data and the responses that the broker expects.</summary>
    private static readonly string[] ExpectedAnswers = ["hello", "first", "second"];

    /// <summary>Checks that scripted steps answer the challenges of a broker.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ScriptedStepsAnswerBrokerChallengesAsync(CancellationToken cancellationToken)
    {
        List<string> answers = [];
        await using var broker = await LoopbackBroker.StartAsync(server => server.ValidatingConnectionAsync += async args =>
        {
            if (args.AuthenticationMethod != Method)
            {
                args.ReasonCode = MqttConnectReasonCode.BadAuthenticationMethod;
                return;
            }

            answers.Add(Encoding.UTF8.GetString(args.AuthenticationData));
            for (var round = 1; round < ExpectedAnswers.Length; round++)
            {
                var result = await args.ExchangeEnhancedAuthenticationAsync(
                    new ExchangeEnhancedAuthenticationOptions { AuthenticationData = Encoding.UTF8.GetBytes($"challenge {round}") },
                    cancellationToken);
                answers.Add(Encoding.UTF8.GetString(result.AuthenticationData));
            }
        });
        using var connection = CreateConnection(broker.Port);
        connection.EnhancedAuthenticationMethod = Method;
        connection.EnhancedAuthenticationData = ExpectedAnswers[0];
        connection.EnhancedAuthenticationSteps.Add(new() { Data = ExpectedAnswers[1] });
        connection.EnhancedAuthenticationSteps.Add(new() { Data = ExpectedAnswers[^1] });
        await using var session = new MqttToolkitSessionService();
        await session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken);
        await Assert.That(answers).IsEquivalentTo(ExpectedAnswers);
        await Assert.That(session.LastConnect!.Result.ResultCode).IsEqualTo(MqttClientConnectResultCode.Success);
    }

    /// <summary>Checks that a topic alias is replaced by the topic that the broker assigned to it.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task TopicAliasIsResolvedAsync(CancellationToken cancellationToken)
    {
        const string last = "2";
        const long expectedMessages = 2;
        var sent = 0;
        await using var broker = await LoopbackBroker.StartAsync(server => server.InterceptingOutboundPacketAsync += args =>
        {
            if (args.Packet is MqttPublishPacket packet)
            {
                packet.Topic = Interlocked.Increment(ref sent) == 1 ? packet.Topic : string.Empty;
                packet.TopicAlias = 1;
            }

            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService();
        using var messages = new Recording<ObservedMessage>(session.Messages);
        using var connection = CreateConnection(broker.Port);
        await session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken);
        _ = await session.SubscribeAsync(Topic, cancellationToken);
        _ = await session.PublishAsync(new MqttApplicationMessageBuilder().WithTopic(Topic).WithPayload("1").Build(), cancellationToken);
        _ = await session.PublishAsync(new MqttApplicationMessageBuilder().WithTopic(Topic).WithPayload(last).Build(), cancellationToken);
        var received = await messages.WaitForAsync(static message => message.Message.Payload == last, cancellationToken);
        await Assert.That(received.Message.Topic).IsEqualTo(Topic);
        await Assert.That(session.Subscriptions.Entries[0].MatchedMessages).IsEqualTo(expectedMessages);
    }

    /// <summary>Checks that a message with an undefined topic alias is shown and reported.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task UndefinedTopicAliasIsReportedAsync(CancellationToken cancellationToken)
    {
        const ushort alias = 5;
        await using var broker = await LoopbackBroker.StartAsync(static server => server.InterceptingOutboundPacketAsync += static args =>
        {
            if (args.Packet is MqttPublishPacket packet)
            {
                packet.Topic = string.Empty;
                packet.TopicAlias = alias;
            }

            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService();
        using var messages = new Recording<ObservedMessage>(session.Messages);
        using var log = new Recording<MqttLogEntry>(session.Log);
        using var connection = CreateConnection(broker.Port);
        await session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken);
        _ = await session.SubscribeAsync(Topic, cancellationToken);
        _ = await session.PublishAsync(new MqttApplicationMessageBuilder().WithTopic(Topic).WithPayload("1").Build(), cancellationToken);
        var received = await messages.WaitForAsync(static message => message.Origin == MessageOrigin.Client, cancellationToken);
        await Assert.That(received.Message.Topic).IsEmpty();
        await Assert.That(log.Contains(static entry => entry is { Level: ToolkitLogLevel.Warning, Message: "The broker used topic alias 5 without defining it." })).IsTrue();
    }

    /// <summary>Checks that a broken connection is reported with its cause.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task BrokenConnectionIsReportedWithCauseAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var session = new MqttToolkitSessionService();
        using var changes = new Recording<ConnectionEvent>(session.Connection);
        using var log = new Recording<MqttLogEntry>(session.Log);
        var transport = new FaultyStreamProvider();
        await session.ConnectAsync(broker.CreateOptions().WithStreamProvider(transport).Build(), cancellationToken);
        transport.Break();
        var loss = await changes.WaitForAsync(static change => change is { State: ConnectionState.Disconnected, Error: not null }, cancellationToken);
        var entry = await log.WaitForAsync(static entry => entry.Message.StartsWith("Disconnected:", StringComparison.Ordinal), cancellationToken);
        await Assert.That(entry.Level).IsEqualTo(ToolkitLogLevel.Warning);
        await Assert.That(entry.Message).EndsWith(loss.Error!.Message);
        await Assert.That(entry.Detail).Contains(FaultyStreamProvider.FaultMessage);
    }

    /// <summary>Creates options for a broker on this computer.</summary>
    /// <param name="port">The port.</param>
    /// <returns>The options.</returns>
    private static ConnectionOptionsViewModel CreateConnection(int port) => new() { Host = IPAddress.Loopback.ToString(), Port = port };
}
