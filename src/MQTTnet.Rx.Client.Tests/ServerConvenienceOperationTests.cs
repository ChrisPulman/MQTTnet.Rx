// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
using RxVoid = System.Reactive.Unit;
#else
using MQTTnet.Rx.Server;
using RxVoid = ReactiveUI.Primitives.RxVoid;
#endif
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;
using ReactiveUI.Primitives.Signals;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the short forms of broker operations and message injection.</summary>
public sealed class ServerConvenienceOperationTests
{
    /// <summary>The topic of injected messages.</summary>
    private const string Topic = "injected/topic";

    /// <summary>The first payload.</summary>
    private const string FirstPayload = "1";

    /// <summary>The second payload.</summary>
    private const string SecondPayload = "2";

    /// <summary>Verifies that every static MQTTnet broker helper has a wrapper of both kinds.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task StaticBrokerHelpers_HaveObservablePairsAsync()
    {
        var assembly = typeof(MqttServer).Assembly;
        var wrappers = new List<MethodInfo>();
        foreach (var type in typeof(MqttServerInjectionExtensions).Assembly.GetExportedTypes())
        {
            wrappers.AddRange(type.GetMethods(BindingFlags.Public | BindingFlags.Static));
        }

        var missing = new List<string>();
        foreach (var name in new[] { "MQTTnet.Server.MqttServerExtensions", "MQTTnet.Server.MqttClientStatusExtensions" })
        {
            foreach (var helper in assembly.GetType(name, true)!.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                var (synchronous, asynchronous) = GetWrapperNames(helper.Name);
                CheckWrapper(wrappers, helper, synchronous, missing);
                CheckWrapper(wrappers, helper, asynchronous, missing);
            }
        }

        await Assert.That(string.Join(Environment.NewLine, missing)).IsEqualTo(string.Empty);
    }

    /// <summary>Verifies that injected text messages reach subscribers and the retained messages.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task InjectApplicationMessage_DeliversTextAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var received = await ReceiveAsync(broker);

        _ = await broker.Server.InjectApplicationMessageOperation(Topic, FirstPayload).FirstAsync(ServerTestSupport.Timeout);
        _ = await broker.Server.ObserveInjectApplicationMessage(Topic, null).FirstAsync(ServerTestSupport.Timeout);
        _ = await broker.Server
            .ObserveInjectApplicationMessage(Topic, SecondPayload, MqttQualityOfServiceLevel.AtLeastOnce, true)
            .FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(await received.NextAsync()).IsEqualTo(FirstPayload);
        await Assert.That(await received.NextAsync()).IsEqualTo(string.Empty);
        await Assert.That(await received.NextAsync()).IsEqualTo(SecondPayload);
        await Assert.That((await broker.Server.GetRetainedMessageAsync(Topic)).ConvertPayloadToString()).IsEqualTo(SecondPayload);
        await Assert.That(() => broker.Server.InjectApplicationMessageOperation(string.Empty, null)).Throws<ArgumentException>();
    }

    /// <summary>Verifies that message sequences are injected in order.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task InjectApplicationMessages_PreserveOrderAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var received = await ReceiveAsync(broker);
        MqttApplicationMessage[] messages = [CreateMessage(FirstPayload), CreateMessage(SecondPayload)];

        var synchronous = await broker.Server.InjectApplicationMessages(Signal.FromEnumerable(messages))
            .CollectAsync(ServerTestSupport.Timeout);
        var asynchronous = new SignalRecorder<RxVoid>();
        await using var subscription = await broker.Server
            .ObserveInjectApplicationMessages(SignalAsync.FromEnumerable(messages))
            .SubscribeAsync(asynchronous, CancellationToken.None);

        await Assert.That(synchronous.Count).IsEqualTo(messages.Length);
        await Assert.That(await asynchronous.EndAsync()).IsNull();
        foreach (var expected in new[] { FirstPayload, SecondPayload, FirstPayload, SecondPayload })
        {
            await Assert.That(await received.NextAsync()).IsEqualTo(expected);
        }
    }

    /// <summary>Verifies that a failed injection ends the sequences with its failure.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task InjectApplicationMessages_ReportFailureAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        MqttApplicationMessage[] messages = [CreateMessage(FirstPayload), CreateMessage(SecondPayload)];
        var synchronous = new SignalRecorder<RxVoid>();
        var asynchronous = new SignalRecorder<RxVoid>();

        using var first = server.InjectApplicationMessages(Signal.FromEnumerable(messages)).Subscribe(synchronous);
        await using var second = await server.ObserveInjectApplicationMessages(SignalAsync.FromEnumerable(messages))
            .SubscribeAsync(asynchronous, CancellationToken.None);

        await Assert.That(await synchronous.EndAsync()).IsTypeOf<InvalidOperationException>();
        await Assert.That(await asynchronous.EndAsync()).IsTypeOf<InvalidOperationException>();
    }

    /// <summary>Verifies the short subscribe forms and every short disconnect form.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ShortForms_SubscribeAndDisconnectClientsAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var server = broker.Server;
        var subscribed = new SignalRecorder<ClientSubscribedTopicEventArgs>();
        using var subscriptions = server.ClientSubscribedTopic().Subscribe(subscribed);
        Func<string, Task>[] operations =
        [
            async id => _ = await server.DisconnectClient(id).FirstAsync(ServerTestSupport.Timeout),
            async id => _ = await server.ObserveDisconnectClient(id).FirstAsync(ServerTestSupport.Timeout),
            async id => _ = await (await GetStatusAsync(server, id)).Disconnect().FirstAsync(ServerTestSupport.Timeout),
            async id => _ = await (await GetStatusAsync(server, id)).ObserveDisconnect().FirstAsync(ServerTestSupport.Timeout),
        ];

        for (var index = 0; index < operations.Length; index++)
        {
            var id = $"client-{index}";
            using var client = await ServerTestSupport.ConnectAsync(broker.Port, id);
            var disconnected = RecordDisconnect(client);
            _ = await server.SubscribeClient(id, $"{Topic}/sync").FirstAsync(ServerTestSupport.Timeout);
            _ = await server.ObserveSubscribeClient(id, $"{Topic}/async").FirstAsync(ServerTestSupport.Timeout);

            await operations[index](id);

            await Assert.That((await subscribed.NextAsync()).TopicFilter.Topic).IsEqualTo($"{Topic}/sync");
            await Assert.That((await subscribed.NextAsync()).TopicFilter.Topic).IsEqualTo($"{Topic}/async");
            await Assert.That(await disconnected.NextAsync())
                .IsEqualTo(MqttClientDisconnectReason.NormalDisconnection);
        }
    }

    /// <summary>Subscribes the probe client to the injected topic.</summary>
    /// <param name="broker">The broker.</param>
    /// <returns>The recorder of the received payloads.</returns>
    private static async Task<SignalRecorder<string>> ReceiveAsync(LiveMqttBroker broker)
    {
        var received = new SignalRecorder<string>();
        broker.ProbeClient.ApplicationMessageReceivedAsync += eventArgs =>
        {
            received.OnNext(eventArgs.ApplicationMessage.ConvertPayloadToString() ?? string.Empty);
            return Task.CompletedTask;
        };
        _ = await broker.ProbeClient.SubscribeAsync(Topic);
        return received;
    }

    /// <summary>Records the reason for the end of a connection.</summary>
    /// <param name="client">The client.</param>
    /// <returns>The recorder of the reason.</returns>
    private static SignalRecorder<MqttClientDisconnectReason> RecordDisconnect(IMqttClient client)
    {
        var disconnected = new SignalRecorder<MqttClientDisconnectReason>();
        client.DisconnectedAsync += eventArgs =>
        {
            disconnected.OnNext(eventArgs.Reason);
            return Task.CompletedTask;
        };
        return disconnected;
    }

    /// <summary>Finds the status of a connected client.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <returns>The status.</returns>
    /// <exception cref="InvalidOperationException">The client is not connected.</exception>
    private static async Task<MqttClientStatus> GetStatusAsync(MqttServer server, string clientId)
    {
        foreach (var client in await server.GetClientsAsync())
        {
            if (client.Id == clientId)
            {
                return client;
            }
        }

        throw new InvalidOperationException($"The client '{clientId}' is not connected.");
    }

    /// <summary>Creates a message for the injected topic.</summary>
    /// <param name="payload">The text payload.</param>
    /// <returns>The message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessage CreateMessage(string payload) =>
        new MqttApplicationMessageBuilder().WithTopic(Topic).WithPayload(payload).Build();

    /// <summary>Maps the name of a MQTTnet helper to the names of its wrappers.</summary>
    /// <param name="name">The helper name.</param>
    /// <returns>The names of the synchronous and the asynchronous wrapper.</returns>
    private static (string Synchronous, string Asynchronous) GetWrapperNames(string name) => name switch
    {
        "InjectApplicationMessage" => ("InjectApplicationMessageOperation", "ObserveInjectApplicationMessage"),
        "SubscribeAsync" => ("SubscribeClient", "ObserveSubscribeClient"),
        _ => (name[..^"Async".Length], $"Observe{name[..^"Async".Length]}"),
    };

    /// <summary>Records a helper whose complete parameter list has no wrapper.</summary>
    /// <param name="wrappers">The available wrappers.</param>
    /// <param name="helper">The MQTTnet helper.</param>
    /// <param name="name">The name of the wrapper.</param>
    /// <param name="missing">The missing wrappers.</param>
    private static void CheckWrapper(List<MethodInfo> wrappers, MethodInfo helper, string name, List<string> missing)
    {
        if (wrappers.Exists(wrapper => wrapper.Name == name && AcceptsParameters(wrapper, helper)))
        {
            return;
        }

        missing.Add($"{name}: {helper}");
    }

    /// <summary>Determines whether a wrapper accepts every argument of a helper.</summary>
    /// <param name="wrapper">The wrapper.</param>
    /// <param name="helper">The MQTTnet helper.</param>
    /// <returns><see langword="true"/> when the parameters match.</returns>
    private static bool AcceptsParameters(MethodInfo wrapper, MethodInfo helper)
    {
        var actual = wrapper.GetParameters();
        var expected = helper.GetParameters();
        if (actual.Length != expected.Length)
        {
            return false;
        }

        for (var index = 0; index < actual.Length; index++)
        {
            if (!actual[index].ParameterType.IsAssignableFrom(expected[index].ParameterType))
            {
                return false;
            }
        }

        return true;
    }
}
