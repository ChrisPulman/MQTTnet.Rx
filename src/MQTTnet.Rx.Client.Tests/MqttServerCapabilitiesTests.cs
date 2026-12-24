// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the broker capabilities of a connection.</summary>
public sealed class MqttServerCapabilitiesTests
{
    /// <summary>The topic of the sample messages.</summary>
    private const string Topic = "limits/value";

    /// <summary>The address of the broker.</summary>
    private const string Host = "127.0.0.1";

    /// <summary>The value of the announced limits.</summary>
    private const ushort Limit = 10;

    /// <summary>The number of connections of a client that connects again.</summary>
    private const int Two = 2;

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Gets a broker that announces no optional capability.</summary>
    private static MqttServerCapabilities Restricted => new MqttClientConnectResult { ReceiveMaximum = Limit }.ToServerCapabilities();

    /// <summary>Verifies announced values are copied.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FromCopiesAnnouncedValuesAsync()
    {
        var capabilities = MqttServerCapabilities.From(new()
        {
            IsSessionPresent = true,
            MaximumQoS = MqttQualityOfServiceLevel.AtLeastOnce,
            RetainAvailable = true,
            WildcardSubscriptionAvailable = true,
            SharedSubscriptionAvailable = true,
            SubscriptionIdentifiersAvailable = true,
            MaximumPacketSize = Limit,
            ReceiveMaximum = Limit,
            TopicAliasMaximum = Limit,
            ServerKeepAlive = Limit,
            SessionExpiryInterval = Limit,
            AssignedClientIdentifier = "assigned",
            ResponseInformation = "answers",
            ServerReference = "backup",
        });

        await Assert.That(capabilities).IsEqualTo(new MqttServerCapabilities
        {
            IsMqtt5 = true,
            IsSessionPresent = true,
            MaximumQoS = MqttQualityOfServiceLevel.AtLeastOnce,
            RetainAvailable = true,
            WildcardSubscriptionAvailable = true,
            SharedSubscriptionAvailable = true,
            SubscriptionIdentifiersAvailable = true,
            MaximumPacketSize = Limit,
            ReceiveMaximum = Limit,
            TopicAliasMaximum = Limit,
            ServerKeepAlive = TimeSpan.FromSeconds(Limit),
            SessionExpiryInterval = Limit,
            AssignedClientIdentifier = "assigned",
            ResponseInformation = "answers",
            ServerReference = "backup",
        });
    }

    /// <summary>Verifies values that MQTT 5 brokers leave out have the defaults of the specification.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FromAppliesDefaultsAsync()
    {
        var capabilities = MqttServerCapabilities.From(new() { ReceiveMaximum = 0, MaximumPacketSize = 0 });

        await Assert.That(capabilities.IsMqtt5).IsTrue();
        await Assert.That(capabilities.ReceiveMaximum).IsEqualTo(ushort.MaxValue);
        await Assert.That(capabilities.MaximumPacketSize).IsNull();
        await Assert.That(capabilities.ServerKeepAlive).IsNull();
    }

    /// <summary>Verifies a real broker reports its version, each time a client connects.</summary>
    /// <param name="surface">The way to call the operation.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MethodDataSource(typeof(ClientSurfaces), nameof(ClientSurfaces.All))]
    public async Task ServerCapabilitiesFollowsConnectionsAsync(ClientSurface surface)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var capabilities = new List<MqttServerCapabilities>();
        var client = broker.BridgeClient;
        var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = Observe(client, surface).Subscribe(value =>
        {
            capabilities.Add(value);
            if (!value.IsMqtt5)
            {
                complete.SetResult();
            }
        });
        foreach (var version in (MqttProtocolVersion[])[MqttProtocolVersion.V500, MqttProtocolVersion.V311])
        {
            _ = await client.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer(Host, broker.Port).WithProtocolVersion(version).Build());
            await client.DisconnectAsync();
        }

        await complete.Task.WaitAsync(Timeout);
        await Assert.That(capabilities[0].IsMqtt5).IsTrue();
        await Assert.That(capabilities[0].RetainAvailable).IsTrue();
        await Assert.That(capabilities[1]).IsEqualTo(new());
        await Assert.That(capabilities[1].MaximumQoS).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
        await Assert.That(capabilities[1].SharedSubscriptionAvailable).IsTrue();
    }

    /// <summary>Verifies that the connection which the pipeline made itself is reported once.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ConnectedPipelineReportsItsConnectionAsync(bool asynchronous)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var options = new MqttClientOptionsBuilder().WithTcpServer(Host, broker.Port).WithProtocolVersion(MqttProtocolVersion.V500).Build();
        var client = broker.BridgeClient;
        var clients = Signal.Emit(client);
        var recorder = new TopicStreamRecorder<MqttServerCapabilities>();
        using var subscription = (asynchronous
            ? clients.ToSignal().WithClientOptions(options).ServerCapabilities().ToObservable()
            : clients.WithClientOptions(options).ServerCapabilities()).Subscribe(recorder);

        _ = await recorder.WaitForCountAsync(1);
        await ServerTestSupport.DisconnectAsync(broker.Server, client);
        _ = await client.ConnectAsync(options);
        var capabilities = await recorder.WaitForCountAsync(Two);

        await Assert.That(capabilities.Length).IsEqualTo(Two);
        await Assert.That(Array.TrueForAll(capabilities, static value => value.IsMqtt5)).IsTrue();
    }

    /// <summary>Verifies that a connection is reported once when its event arrives after its answer is known.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ConnectedEventDoesNotRepeatTheConnectionAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        var recorder = new TopicStreamRecorder<MqttServerCapabilities>();
        using var subscription = client.ServerCapabilities().Subscribe(recorder);
        await Assert.That(recorder.Values).IsEmpty();
        var result = new MqttClientConnectResult { ReceiveMaximum = Limit };

        await client.RaiseConnectedAsync(result);
        await client.RaiseConnectedAsync(result);

        await Assert.That(recorder.Values.Length).IsEqualTo(1);
        await Assert.That(recorder.Values[0].ReceiveMaximum).IsEqualTo(Limit);
    }

    /// <summary>Verifies that the announcement of an earlier connection is not reported for a later one.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EndedConnectionIsNotReportedAsync()
    {
        using var client = new ScriptedMqttClient();
        client.ConnectHandler = async (_, _) =>
        {
            var result = new MqttClientConnectResult { ReceiveMaximum = Limit };
            await client.RaiseConnectedAsync(result);
            return result;
        };
        var options = new MqttClientOptionsBuilder().WithTcpServer(Host).Build();
        _ = await client.Connect(options).FirstAsync(Timeout);
        var current = new TopicStreamRecorder<MqttServerCapabilities>();
        using var currentSubscription = client.ServerCapabilities().Subscribe(current);
        await Assert.That(current.Values.Length).IsEqualTo(1);

        client.SetConnected(false);
        var offline = new TopicStreamRecorder<MqttServerCapabilities>();
        using var offlineSubscription = client.ServerCapabilities().Subscribe(offline);
        await client.RaiseConnectingAsync();
        client.SetConnected(true);
        var connecting = new TopicStreamRecorder<MqttServerCapabilities>();
        using var connectingSubscription = client.ServerCapabilities().Subscribe(connecting);

        await Assert.That(offline.Values).IsEmpty();
        await Assert.That(connecting.Values).IsEmpty();
    }

    /// <summary>Verifies each message property that the broker does not accept is reported.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ValidateReportsMessageViolationsAsync()
    {
        var message = new MqttApplicationMessage { Topic = Topic, TopicAlias = 1, Retain = true, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce };
        var violations = Restricted.Validate(message);

        await Assert.That(Join(violations)).IsEqualTo("MaximumQoS,Retain,TopicAlias");
        await Assert.That(violations[0].Detail).Contains(nameof(MqttQualityOfServiceLevel.AtLeastOnce));
        await Assert.That(new MqttServerCapabilities { TopicAliasMaximum = 1 }.Validate(message)).IsEmpty();
    }

    /// <summary>Verifies the packet size is compared with the size that the client sends.</summary>
    /// <param name="qualityOfServiceLevel">The quality of service of the message.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(MqttQualityOfServiceLevel.AtMostOnce)]
    [Arguments(MqttQualityOfServiceLevel.ExactlyOnce)]
    public async Task ValidateMeasuresPacketAsync(MqttQualityOfServiceLevel qualityOfServiceLevel)
    {
        var message = new MqttApplicationMessage { Topic = Topic, Dup = true, Payload = new(new byte[Limit]), QualityOfServiceLevel = qualityOfServiceLevel };
        await using var broker = await LiveMqttBroker.StartAsync();
        var published = broker.BridgeClient.TracePackets().WherePacketType(MqttControlPacketType.Publish).FirstAsync(Timeout);
        _ = await broker.ConnectClientsAsync();
        message.Dup = false;
        _ = await broker.BridgeClient.PublishAsync(message);
        message.Dup = true;
        var size = (uint)(await published).Length;

        await Assert.That(new MqttServerCapabilities { MaximumPacketSize = size }.Validate(message)).IsEmpty();
        var violations = new MqttServerCapabilities { MaximumPacketSize = size - 1 }.Validate(message);
        await Assert.That(Join(violations)).IsEqualTo("MaximumPacketSize");
        await Assert.That(violations[0].Detail).Contains($"has {size} bytes");
    }

    /// <summary>Verifies each subscription property that the broker does not accept is reported.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ValidateReportsSubscriptionViolationsAsync()
    {
        List<MqttTopicFilter> topicFilters = [new() { Topic = Topic }, new() { Topic = "a/+" }, new() { Topic = "$share/group/a/#" }];
        var options = new MqttClientSubscribeOptions { SubscriptionIdentifier = 1, TopicFilters = topicFilters };

        await Assert.That(Join(Restricted.Validate(options))).IsEqualTo("SubscriptionIdentifier,WildcardSubscription,WildcardSubscription,SharedSubscription");
        await Assert.That(new MqttServerCapabilities { SubscriptionIdentifiersAvailable = true }.Validate(options)).IsEmpty();
        await Assert.That(Restricted.Validate(new MqttClientSubscribeOptions { TopicFilters = [new() { Topic = Topic }] })).IsEmpty();
    }

    /// <summary>Verifies missing arguments are rejected.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectsMissingArgumentsAsync()
    {
        await Assert.That(static () => MqttServerCapabilities.From(null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => Restricted.Validate((MqttApplicationMessage)null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => Restricted.Validate((MqttClientSubscribeOptions)null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Observes capabilities in one of the supported ways.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="surface">The way to call the operation.</param>
    /// <returns>The capabilities.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The way is unknown.</exception>
    private static IObservable<MqttServerCapabilities> Observe(IMqttClient client, ClientSurface surface) => surface switch
    {
        ClientSurface.Client => client.ServerCapabilities(),
        ClientSurface.AsyncClient => client.ObserveServerCapabilities().ToObservable(),
        ClientSurface.Sequence => Signal.Emit(client).ServerCapabilities(),
        ClientSurface.AsyncSequence => Signal.Emit(client).ToSignal().ServerCapabilities().ToObservable(),
        ClientSurface.Resilient => ClientSurfaces.WrapResilient(client).ServerCapabilities(),
        ClientSurface.AsyncResilient => ClientSurfaces.WrapResilient(client).ObserveServerCapabilities().ToObservable(),
        ClientSurface.ResilientSequence => Signal.Emit(ClientSurfaces.WrapResilient(client)).ServerCapabilities(),
        ClientSurface.AsyncResilientSequence => Signal.Emit(ClientSurfaces.WrapResilient(client)).ToSignal().ServerCapabilities().ToObservable(),
        _ => throw new ArgumentOutOfRangeException(nameof(surface)),
    };

    /// <summary>Lists the violated capabilities.</summary>
    /// <param name="violations">The violations.</param>
    /// <returns>The names of the capabilities.</returns>
    private static string Join(IReadOnlyList<MqttCapabilityViolation> violations)
    {
        var names = new string[violations.Count];
        for (var index = 0; index < names.Length; index++)
        {
            names[index] = violations[index].Capability.ToString();
        }

        return string.Join(',', names);
    }
}
