// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Diagnostics;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the comparison of requested and answered connection settings.</summary>
public sealed class NegotiatedSessionTests
{
    /// <summary>The name of the setting that shows the answer.</summary>
    private const string ConnectionName = "Connection";

    /// <summary>The text for a value without a limit.</summary>
    private const string NoLimit = "No limit";

    /// <summary>The name of the session expiry setting.</summary>
    private const string Expiry = "Session expiry";

    /// <summary>The name of the keep-alive setting.</summary>
    private const string KeepAlive = "Keep alive";

    /// <summary>The text for a value that applies unchanged.</summary>
    private const string AsRequested = "As requested";

    /// <summary>The text for a value that is not part of the packet.</summary>
    private const string NotStated = "Not stated";

    /// <summary>Checks that an answer without limits marks nothing.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnlimitedAnswerMarksNothingAsync()
    {
        var values = Compare(CreateOptions(), CreateAnswer(0, null, null));
        await Assert.That(NegotiatedSession.DescribeDifferences(values)).IsEmpty();
        await AssertAsync(values, ConnectionName, "MQTT 5.0", "Accepted");
        await AssertAsync(values, "Client identifier", "plc", AsRequested);
        await AssertAsync(values, "Session", "New", "New");
        await AssertAsync(values, Expiry, "Ends on disconnect", AsRequested);
        await AssertAsync(values, KeepAlive, "15 s", AsRequested);
        await AssertAsync(values, "Receive maximum", NoLimit, NoLimit);
        await AssertAsync(values, "Maximum packet size", NoLimit, NoLimit);
        await AssertAsync(values, "Topic alias maximum", "0", "0");
        await AssertAsync(values, "Maximum QoS", string.Empty, "2");
        await AssertAsync(values, "Shared subscriptions", string.Empty, "Available");
    }

    /// <summary>Checks that every replaced and restricted value is marked and explained.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RestrictionsAreMarkedAsync()
    {
        const int limit = 10;
        const int packetSize = 1_024;
        const int expiry = 60;
        var options = CreateOptions();
        options.ClientId = string.Empty;
        options.CleanSession = false;
        options.SessionExpiryInterval = uint.MaxValue;
        options.RequestResponseInformation = true;
        options.AuthenticationMethod = "SCRAM";
        options.TopicAliasMaximum = limit;
        var values = Compare(options, new()
        {
            AssignedClientIdentifier = "auto-1",
            ServerKeepAlive = limit,
            SessionExpiryInterval = expiry,
            ReceiveMaximum = limit,
            MaximumPacketSize = packetSize,
            MaximumQoS = MqttQualityOfServiceLevel.AtLeastOnce,
            ServerReference = "other:1883",
            ReasonString = "limited",
            UserProperties = [new("site", "north"u8.ToArray()), new("api-key", "hidden"u8.ToArray())],
        });
        await Assert.That(NegotiatedSession.DescribeDifferences(values)).IsEqualTo(
            "Client identifier: auto-1; Session: New; Session expiry: 60 s; Keep alive: 10 s; Receive maximum: 10; Maximum packet size: 1,024 bytes; "
            + "Maximum QoS: 1; Retained messages: Not available; Wildcard filters: Not available; Shared subscriptions: Not available; "
            + "Subscription identifiers: Not available; Authentication method: Not stated; Response information: Not stated; Other broker: other:1883");
        await AssertAsync(values, "Client identifier", "None", "auto-1");
        await AssertAsync(values, Expiry, "Never expires", "60 s");
        await AssertAsync(values, "User property site", string.Empty, "north");
        await AssertAsync(values, "User property api-key", string.Empty, "***");
        await Assert.That(Find(values, ConnectionName).Note).IsEqualTo("limited");
        await Assert.That(Find(values, "Session").Note).StartsWith("The broker had no stored session.");
        await Assert.That(Find(values, KeepAlive).Note).StartsWith("The client uses this period");
    }

    /// <summary>Checks the periods that need no change of the request.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task KeepAliveIsComparedAsync()
    {
        const int granted = 30;
        var answer = CreateAnswer(granted, null, null);
        var options = CreateOptions();
        await Assert.That(Find(Compare(options, answer), KeepAlive).Note).IsEqualTo("The broker accepts longer pauses than requested.");
        options.KeepAlivePeriod = TimeSpan.FromSeconds(granted);
        await AssertAsync(Compare(options, answer), KeepAlive, "30 s", AsRequested);
        options.KeepAlivePeriod = TimeSpan.Zero;
        await AssertAsync(Compare(options, answer), KeepAlive, "Switched off", "30 s");
    }

    /// <summary>Checks the answers that MQTTnet cannot tell apart, and the settings that only some connections use.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OptionalAnswersAreShownAsync()
    {
        const int expiry = 3_600;
        const string method = "SCRAM";
        var answer = CreateAnswer(0, "reply/plc", method);
        var options = CreateOptions();
        options.SessionExpiryInterval = expiry;
        options.RequestResponseInformation = true;
        options.AuthenticationMethod = method;
        var values = Compare(options, answer);
        await AssertAsync(values, Expiry, "3,600 s", "0 s or not stated");
        await AssertAsync(values, "Response information", "Requested", "reply/plc");
        await AssertAsync(values, "Authentication method", method, method);
        await Assert.That(NegotiatedSession.DescribeDifferences(values)).IsEqualTo("Session: Continue");
        options.AuthenticationMethod = null;
        await Assert.That(Find(Compare(options, answer), "Authentication method").IsDifferent).IsTrue();
    }

    /// <summary>Checks that older protocol versions show no limits.</summary>
    /// <param name="version">The protocol version.</param>
    /// <param name="name">The displayed version.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(MqttProtocolVersion.V310, "MQTT 3.1")]
    [Arguments(MqttProtocolVersion.V311, "MQTT 3.1.1")]
    public async Task OlderVersionsHaveNoLimitsAsync(MqttProtocolVersion version, string name)
    {
        var options = CreateOptions();
        options.ProtocolVersion = version;
        var values = Compare(options, new());
        await AssertAsync(values, ConnectionName, name, "Accepted");
        await AssertAsync(values, KeepAlive, "15 s", AsRequested);
        await AssertAsync(values, "Limits", string.Empty, NotStated);
        await Assert.That(NegotiatedSession.DescribeDifferences(values)).IsEmpty();
    }

    /// <summary>Checks that a refused connection shows only the reason.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RefusalIsExplainedAsync()
    {
        var values = Compare(CreateOptions(), new() { ResultCode = MqttClientConnectResultCode.NotAuthorized });
        await Assert.That(values).Count().IsEqualTo(1);
        await AssertAsync(values, ConnectionName, "MQTT 5.0", "NotAuthorized");
        await Assert.That(values[0].Note).Contains("check the access rules of the broker");
    }

    /// <summary>Checks the values of a setting.</summary>
    /// <param name="values">The settings.</param>
    /// <param name="name">The name.</param>
    /// <param name="client">The expected value of the client.</param>
    /// <param name="broker">The expected value of the broker.</param>
    /// <returns>The asynchronous assertions.</returns>
    private static async Task AssertAsync(IReadOnlyList<NegotiatedValue> values, string name, string client, string broker)
    {
        var value = Find(values, name);
        await Assert.That(value.Client).IsEqualTo(client);
        await Assert.That(value.Broker).IsEqualTo(broker);
    }

    /// <summary>Compares a request with an answer.</summary>
    /// <param name="options">The request.</param>
    /// <param name="result">The answer.</param>
    /// <returns>The settings.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IReadOnlyList<NegotiatedValue> Compare(MqttClientOptions options, MqttClientConnectResult result) =>
        NegotiatedSession.Compare(new(DateTimeOffset.UnixEpoch, options, result));

    /// <summary>Creates an answer without limits.</summary>
    /// <param name="keepAlive">The keep-alive period in seconds, or zero.</param>
    /// <param name="responseInformation">The response information. A session is present when it is given.</param>
    /// <param name="authenticationMethod">The authentication method.</param>
    /// <returns>The answer.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientConnectResult CreateAnswer(ushort keepAlive, string? responseInformation, string? authenticationMethod) => new()
    {
        IsSessionPresent = responseInformation is not null,
        ServerKeepAlive = keepAlive,
        ResponseInformation = responseInformation,
        AuthenticationMethod = authenticationMethod,
        MaximumQoS = MqttQualityOfServiceLevel.ExactlyOnce,
        RetainAvailable = true,
        WildcardSubscriptionAvailable = true,
        SharedSubscriptionAvailable = true,
        SubscriptionIdentifiersAvailable = true,
    };

    /// <summary>Creates an MQTT 5 request.</summary>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptions CreateOptions() => new() { ClientId = "plc", ProtocolVersion = MqttProtocolVersion.V500 };

    /// <summary>Finds a setting.</summary>
    /// <param name="values">The settings.</param>
    /// <param name="name">The name.</param>
    /// <returns>The setting.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing.</exception>
    private static NegotiatedValue Find(IReadOnlyList<NegotiatedValue> values, string name)
    {
        foreach (var value in values)
        {
            if (value.Name == name)
            {
                return value;
            }
        }

        throw new InvalidOperationException($"The setting {name} is missing.");
    }
}
