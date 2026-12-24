// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies that every offered MQTT version works with the default options.</summary>
public sealed class ConnectionProtocolVersionTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The TLS options that a WebSocket cannot apply.</summary>
    private static readonly string[] WebSocketTlsOptions = ["TLS versions", "TLS application protocols", "TLS target host"];

    /// <summary>Checks connect, subscribe, publish and receive with default options.</summary>
    /// <param name="version">The protocol version.</param>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    [Arguments(MqttProtocolVersion.V310)]
    [Arguments(MqttProtocolVersion.V311)]
    [Arguments(MqttProtocolVersion.V500)]
    public async Task DefaultOptionsWorkWithEveryVersionAsync(MqttProtocolVersion version, CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var session = new MqttToolkitSessionService();
        using var messages = new Recording<ObservedMessage>(session.Messages);
        using var connection = new ConnectionOptionsViewModel { Host = IPAddress.Loopback.ToString(), Port = broker.Port, ProtocolVersion = version, WillTopic = "state/offline" };
        await Assert.That(connection.ProtocolVersions).Contains(version);
        await session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken);
        _ = await session.SubscribeAsync(new SubscriptionViewModel().ToRequest(), cancellationToken);
        var publisher = new PublishMessageViewModel { Topic = Topic, Payload = "{}" };
        _ = await session.PublishAsync(publisher.BuildMessage(version), cancellationToken);
        var received = await messages.WaitForAsync(static message => message.Origin == MessageOrigin.Client, cancellationToken);
        await Assert.That(received.Message.Topic).IsEqualTo(Topic);
        await Assert.That(session.LastConnect!.Options.ProtocolVersion).IsEqualTo(version);
    }

    /// <summary>Checks that every option without effect is named for an older MQTT version.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OptionsWithoutEffectAreNamedAsync()
    {
        const int expiry = 60;
        const ushort limit = 5;
        using var connection = new ConnectionOptionsViewModel { ProtocolVersion = MqttProtocolVersion.V311 };
        await Assert.That(connection.GetIgnoredOptions()).IsEmpty();
        connection.UserProperties.Add(new());
        connection.WillTopic = Topic;
        await Assert.That(connection.GetIgnoredOptions()).IsEmpty();
        connection.UserProperties.Add(new() { Name = "site", Value = "north" });
        connection.SessionExpirySeconds = expiry;
        connection.ReceiveMaximum = limit;
        connection.TopicAliasMaximum = limit;
        connection.MaximumPacketSize = limit;
        connection.RequestResponseInformation = true;
        connection.EnhancedAuthenticationMethod = "SCRAM";
        connection.WillDelaySeconds = expiry;
        connection.WillMessageExpirySeconds = expiry;
        connection.WillResponseTopic = Topic;
        connection.WillCorrelationData = "42";
        connection.WillUserProperties.Add(new() { Name = "site", Value = "north" });
        string[] expected =
        [
            "session expiry",
            "receive maximum",
            "topic alias maximum",
            "maximum packet size",
            "response information",
            "user properties",
            "enhanced authentication",
            "will delay",
            "will message expiry",
            "will response topic",
            "will correlation data",
            "will user properties",
        ];
        await Assert.That(connection.GetIgnoredOptions()).IsEquivalentTo(expected);
        await Assert.That(connection.BuildClientOptions().SessionExpiryInterval).IsEqualTo(0U);
        connection.ProtocolVersion = MqttProtocolVersion.V500;
        await Assert.That(connection.GetIgnoredOptions()).IsEmpty();
    }

    /// <summary>Checks that TLS options without effect on a WebSocket are named.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task WebSocketTlsOptionsWithoutEffectAreNamedAsync()
    {
        using var connection = new ConnectionOptionsViewModel { TransportMode = MqttTransportMode.Uri, ConnectionUri = "wss://localhost/mqtt", UseTls = true };
        await Assert.That(connection.GetIgnoredOptions()).IsEmpty();
        connection.SslProtocols = connection.SslProtocolOptions[^1];
        connection.TlsApplicationProtocols = "h2";
        connection.TlsTargetHost = "broker.example";
        await Assert.That(connection.GetIgnoredOptions()).IsEquivalentTo(WebSocketTlsOptions);
        connection.TransportMode = MqttTransportMode.Tcp;
        await Assert.That(connection.GetIgnoredOptions()).IsEmpty();
    }

    /// <summary>Checks that authentication steps without a method are reported before the connection starts.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task AuthenticationStepsNeedMethodAsync()
    {
        using var connection = new ConnectionOptionsViewModel();
        connection.EnhancedAuthenticationSteps.Add(new() { Data = "response", ReasonCode = MqttAuthenticateReasonCode.ContinueAuthentication });
        await Assert.That(connection.BuildClientOptions).Throws<InvalidOperationException>();
    }
}
