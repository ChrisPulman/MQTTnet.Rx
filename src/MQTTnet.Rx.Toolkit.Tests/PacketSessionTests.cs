// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Packets;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the packets of a real broker and a real client.</summary>
public sealed class PacketSessionTests
{
    /// <summary>The time limit of a test in seconds.</summary>
    private const int TimeoutSeconds = 30;

    /// <summary>The user name that the broker refuses.</summary>
    private const string RefusedUser = "guest";

    /// <summary>The explanation of the broker.</summary>
    private const string RefusalText = "guests are not welcome";

    /// <summary>The name of the answer to a connection request.</summary>
    private const string ConnAck = "CONNACK";

    /// <summary>The observer of the broker packets.</summary>
    private const string Broker = "Broker";

    /// <summary>Checks connection requests, refused clients and older protocol versions, which MQTTnet does not report by its packet events.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BrokerReportsConnectionsAsync()
    {
        const int acknowledgementSize = 4;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TimeoutSeconds));
        await using var session = new MqttToolkitSessionService();
        using var feed = new PacketFeed(session);
        using var packets = new Recording<PacketEntry>(feed.Packets);
        var port = LoopbackBroker.FindPort();
        var options = new EmbeddedBrokerOptions(port, BrokerBindScope.Loopback, null)
        {
            Prepare = static server => server.ValidatingConnection().SubscribePrimitives(static args =>
            {
                if (args.UserName == RefusedUser)
                {
                    args.ReasonCode = MqttConnectReasonCode.NotAuthorized;
                    args.ReasonString = RefusalText;
                }
            }),
        };
        await session.StartEmbeddedServerAsync(options, timeout.Token);
        var refusedOptions = LoopbackBroker.CreateOptions(port).WithCredentials(RefusedUser, [1]).Build();
        await Assert.That(() => session.ConnectAsync(refusedOptions, timeout.Token)).Throws<Exception>();
        var refused = await packets.WaitForAsync(static entry => entry is { Name: ConnAck, Source: Broker, IsFailure: true }, timeout.Token);
        await Assert.That(refused.ReasonText).IsEqualTo(nameof(MqttConnectReasonCode.NotAuthorized));
        await Assert.That(refused.Reason!.Explanation).Contains(RefusalText);
        var request = await packets.WaitForAsync(static entry => entry is { Name: "CONNECT", Source: Broker }, timeout.Token);
        var details = string.Join(' ', PacketDetails.GetFields(request));
        await Assert.That(details).DoesNotContain(RefusedUser).And.Contains("Password, Value = ***");
        await session.ConnectAsync(LoopbackBroker.CreateOptions(port).WithProtocolVersion(MqttProtocolVersion.V311).Build(), timeout.Token);
        _ = await session.PublishAsync(new() { Topic = "plant/value", QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce }, timeout.Token);
        var acknowledged = await packets.WaitForAsync(static entry => entry is { Name: "PUBACK", Source: Broker }, timeout.Token);
        await Assert.That(acknowledged.Length).IsEqualTo(acknowledgementSize);
        await Assert.That(acknowledged.ClientId).IsEqualTo(LoopbackBroker.ClientId);
        await session.DisconnectAsync(timeout.Token);
        await session.StopEmbeddedServerAsync(timeout.Token);
    }

    /// <summary>Checks that a client without an identifier is listed with the identifier assigned by the broker, or as refused.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ClientWithoutIdentifierIsReportedAsync()
    {
        const string assigned = "assigned-1";
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TimeoutSeconds));
        await using var session = new MqttToolkitSessionService();
        using var feed = new PacketFeed(session);
        using var packets = new Recording<PacketEntry>(feed.Packets);
        var port = LoopbackBroker.FindPort();
        var options = new EmbeddedBrokerOptions(port, BrokerBindScope.Loopback, null)
        {
            Prepare = static server => server.ValidatingConnection().SubscribePrimitives(static args => args.AssignedClientIdentifier = assigned),
        };
        await session.StartEmbeddedServerAsync(options, timeout.Token);
        await session.ConnectAsync(LoopbackBroker.CreateOptions(port).WithClientId(string.Empty).Build(), timeout.Token);
        _ = await packets.WaitForAsync(static entry => entry is { Name: "CONNECT", Source: Broker, ClientId: assigned }, timeout.Token);
        _ = await packets.WaitForAsync(static entry => entry is { Name: ConnAck, Source: "Client", ClientId: assigned }, timeout.Token);
        await session.DisconnectAsync(timeout.Token);
        var older = LoopbackBroker.CreateOptions(port).WithClientId(string.Empty).WithProtocolVersion(MqttProtocolVersion.V311).Build();
        await Assert.That(() => session.ConnectAsync(older, timeout.Token)).Throws<Exception>();
        var refused = await packets.WaitForAsync(static entry => entry is { Name: ConnAck, Source: Broker, IsFailure: true }, timeout.Token);
        await Assert.That(refused.ClientId).IsEmpty();
        await Assert.That(refused.ReasonText).IsEqualTo(nameof(MqttConnectReasonCode.ClientIdentifierNotValid));
        await session.StopEmbeddedServerAsync(timeout.Token);
    }
}
