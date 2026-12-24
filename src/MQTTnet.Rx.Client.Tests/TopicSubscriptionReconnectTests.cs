// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client.Tests.Helpers;
using MQTTnet.Server;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies topic pipelines against a real broker that drops its clients.</summary>
public sealed class TopicSubscriptionReconnectTests
{
    /// <summary>The subscribed topic.</summary>
    private const string Topic = "reconnect/topic";

    /// <summary>The delay before the client connects again.</summary>
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromMilliseconds(50);

    /// <summary>The longest time a test waits for the broker.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a dropped client receives every message once after it connected again.</summary>
    /// <param name="cleanSession">Whether the broker forgets the subscription with the connection.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task DroppedClientReceivesEveryMessageOnceAsync(bool cleanSession)
    {
        await using var broker = await LiveMqttBroker.StartAsync(static options => options.WithPersistentSessions(), CancellationToken.None);
        var released = Task.CompletedTask;
        broker.Server.ValidatingConnectionAsync += _ => released;
        _ = await broker.ProbeClient.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", broker.Port).Build());
        var options = new MqttClientOptionsBuilder()
            .WithClientId(broker.BridgeClientId)
            .WithTcpServer("127.0.0.1", broker.Port)
            .WithCleanStart(cleanSession)
            .WithSessionExpiryInterval(cleanSession ? 0U : uint.MaxValue)
            .Build();
        _ = await broker.BridgeClient.ConnectAsync(options);
        string[] payloads = ["one", "two", "three"];
        var recorder = new TopicStreamRecorder<string>();
        var subscribed = NextSubscription(broker.Server);
        var connections = new TopicStreamRecorder<IMqttClient>();
        IObserver<IMqttClient> connectionObserver = connections;
        var clients = new OpenSource<IMqttClient>(broker.BridgeClient).WithAutoReconnect(ReconnectDelay).Select(client =>
        {
            connectionObserver.OnNext(client);
            return client;
        });
        using var subscription = clients.SubscribeToTopic(Topic).ToUtf8String().Subscribe(recorder);
        await subscribed.WaitAsync(WaitLimit);
        _ = await broker.ProbeClient.PublishStringAsync(Topic, payloads[0]);
        _ = await recorder.WaitForCountAsync(1);

        for (var index = 1; index < payloads.Length; index++)
        {
            subscribed = cleanSession ? NextSubscription(broker.Server) : Task.CompletedTask;

            // The broker accepts the next connection only after it finished the previous one.
            released = NextDisconnection(broker.Server);
            await broker.Server.DisconnectClientAsync(broker.BridgeClientId, new MqttServerClientDisconnectOptionsBuilder().Build());
            _ = await connections.WaitForCountAsync(index + 1);
            await subscribed.WaitAsync(WaitLimit);
            _ = await broker.ProbeClient.PublishStringAsync(Topic, payloads[index]);
            _ = await recorder.WaitForCountAsync(index + 1);
        }

        await Assert.That(string.Join(' ', recorder.Values)).IsEqualTo(string.Join(' ', payloads));
    }

    /// <summary>Waits until the broker finished the connection of a client.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>A task that completes with the end of the connection.</returns>
    private static async Task NextDisconnection(MqttServer server)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<ClientDisconnectedEventArgs, Task> handler = _ => signal.TrySetResult() ? Task.CompletedTask : signal.Task;
        server.ClientDisconnectedAsync += handler;
        try
        {
            await signal.Task;
        }
        finally
        {
            server.ClientDisconnectedAsync -= handler;
        }
    }

    /// <summary>Waits for the next subscription at the broker.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>A task that completes with the subscription.</returns>
    private static async Task NextSubscription(MqttServer server)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<ClientSubscribedTopicEventArgs, Task> handler = _ => signal.TrySetResult() ? Task.CompletedTask : signal.Task;
        server.ClientSubscribedTopicAsync += handler;
        try
        {
            await signal.Task;
        }
        finally
        {
            server.ClientSubscribedTopicAsync -= handler;
        }
    }
}
