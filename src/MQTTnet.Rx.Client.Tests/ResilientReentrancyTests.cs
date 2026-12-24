// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using MQTTnet.Server;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that every callback can stop, dispose and restart a client that is connected to a real broker.</summary>
[NotInParallel]
public sealed class ResilientReentrancyTests
{
    /// <summary>The number of bits behind the packet type in the first byte.</summary>
    private const int PacketTypeOffset = 4;

    /// <summary>A synchronous callback can end or restart its client.</summary>
    /// <param name="callback">The callback.</param>
    /// <param name="action">What the callback does.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MatrixDataSource]
    public async Task SynchronousCallback_CanEndItsClientAsync(
        [Matrix(
            ResilientCallback.Connected,
            ResilientCallback.Disconnected,
            ResilientCallback.ConnectingFailed,
            ResilientCallback.ConnectionStateChanged,
            ResilientCallback.SubscriptionsChanged,
            ResilientCallback.SynchronizingSubscriptionsFailed,
            ResilientCallback.ApplicationMessageReceived,
            ResilientCallback.InterceptingPublishMessage,
            ResilientCallback.ApplicationMessageProcessed,
            ResilientCallback.ApplicationMessageSkipped,
            ResilientCallback.PendingCountChanged,
            ResilientCallback.ShouldRetryConnect,
            ResilientCallback.ShouldRetryPublish,
            ResilientCallback.ServerRedirect)] ResilientCallback callback,
        [Matrix] ResilientCallbackAction action)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var session = new Session(broker, action);
        ProvokeCallback(broker.Server, callback);
        SubscribeObserver(session.Client, callback, session.Act);
        ConfigureDecision(session, callback);

        await session.RunAsync();
    }

    /// <summary>An awaited handler can end or restart its client.</summary>
    /// <param name="callback">The callback.</param>
    /// <param name="action">What the handler does.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MatrixDataSource]
    public async Task AwaitedHandler_CanEndItsClientAsync(
        [Matrix(
            ResilientCallback.Connected,
            ResilientCallback.Disconnected,
            ResilientCallback.ConnectingFailed,
            ResilientCallback.ConnectionStateChanged,
            ResilientCallback.SubscriptionsChanged,
            ResilientCallback.SynchronizingSubscriptionsFailed,
            ResilientCallback.ApplicationMessageReceived,
            ResilientCallback.InterceptingPublishMessage,
            ResilientCallback.ApplicationMessageProcessed,
            ResilientCallback.ApplicationMessageSkipped)] ResilientCallback callback,
        [Matrix] ResilientCallbackAction action)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var session = new Session(broker, action);
        ProvokeCallback(broker.Server, callback);
        using var registration = RegisterHandler(session.Client, callback, session.ActAsync);

        await session.RunAsync();
    }

    /// <summary>A handler of the underlying client that runs inside a request of the resilient client can end it.</summary>
    /// <param name="callback">The callback.</param>
    /// <param name="action">What the handler does.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MatrixDataSource]
    public async Task HandlerOfTheUnderlyingClient_CanEndTheClientAsync(
        [Matrix(ResilientCallback.Connecting, ResilientCallback.InspectPublish, ResilientCallback.InspectSubscribe)] ResilientCallback callback,
        [Matrix(ResilientCallbackAction.Stop, ResilientCallbackAction.Dispose)] ResilientCallbackAction action)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var session = new Session(broker, action);
        if (callback == ResilientCallback.Connecting)
        {
            session.Client.InternalClient.ConnectingAsync += _ => session.ActAsync().AsTask();
        }
        else
        {
            var packetType = callback == ResilientCallback.InspectPublish ? MqttControlPacketType.Publish : MqttControlPacketType.Subscribe;
            session.Client.InternalClient.InspectPacketAsync += args => IsSending(args, packetType) ? session.ActAsync().AsTask() : Task.CompletedTask;
        }

        await session.RunAsync();
    }

    /// <summary>The inspector of the DISCONNECT packet can dispose the client that is stopping.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task InspectorOfTheDisconnect_CanDisposeTheClientAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var session = new Session(broker, ResilientCallbackAction.Dispose);
        session.Client.InternalClient.InspectPacketAsync += args =>
            IsSending(args, MqttControlPacketType.Disconnect) ? session.ActAsync().AsTask() : Task.CompletedTask;
        session.Client.ApplicationMessageProcessedEvent += (_, _) => _ = session.Client.StopAsync();

        await session.RunAsync();
    }

    /// <summary>Lets the broker cause the callback once.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="callback">The callback.</param>
    private static void ProvokeCallback(MqttServer server, ResilientCallback callback)
    {
        var count = 0;
        if (callback is ResilientCallback.ConnectingFailed or ResilientCallback.ShouldRetryConnect or ResilientCallback.ServerRedirect)
        {
            server.ValidatingConnectionAsync += args =>
            {
                args.ReasonCode = Interlocked.Increment(ref count) == 1 ? MqttConnectReasonCode.ServerMoved : MqttConnectReasonCode.Success;
                args.ServerReference = "other-broker";
                return Task.CompletedTask;
            };
        }
        else if (callback == ResilientCallback.SynchronizingSubscriptionsFailed)
        {
            server.InterceptingSubscriptionAsync += args =>
            {
                args.Response.ReasonCode = Interlocked.Increment(ref count) == 1 ? MqttSubscribeReasonCode.NotAuthorized : MqttSubscribeReasonCode.GrantedQoS1;
                return Task.CompletedTask;
            };
        }
        else if (callback == ResilientCallback.Disconnected)
        {
            server.ClientSubscribedTopicAsync += args =>
            {
                if (Interlocked.Increment(ref count) == 1)
                {
                    _ = Task.Run(() => server.DisconnectClientAsync(args.ClientId, new()));
                }

                return Task.CompletedTask;
            };
        }
    }

    /// <summary>Subscribes to an event.</summary>
    /// <param name="client">The client.</param>
    /// <param name="callback">The callback.</param>
    /// <param name="action">Runs in the callback.</param>
    private static void SubscribeObserver(IResilientMqttClient client, ResilientCallback callback, Action action)
    {
        Action subscribe = callback switch
        {
            ResilientCallback.Connected => () => client.ConnectedEvent += (_, _) => action(),
            ResilientCallback.Disconnected => () => client.DisconnectedEvent += (_, _) => action(),
            ResilientCallback.ConnectingFailed => () => client.ConnectingFailedEvent += (_, _) => action(),
            ResilientCallback.ConnectionStateChanged => () => client.ConnectionStateChangedEvent += (_, _) => action(),
            ResilientCallback.SubscriptionsChanged => () => client.SubscriptionsChangedEvent += (_, _) => action(),
            ResilientCallback.SynchronizingSubscriptionsFailed => () => client.SynchronizingSubscriptionsFailedEvent += (_, _) => action(),
            ResilientCallback.ApplicationMessageReceived => () => client.ApplicationMessageReceivedEvent += (_, _) => action(),
            ResilientCallback.InterceptingPublishMessage => () => client.InterceptingPublishMessageEvent += (_, _) => action(),
            ResilientCallback.ApplicationMessageProcessed => () => client.ApplicationMessageProcessedEvent += (_, _) => action(),
            ResilientCallback.ApplicationMessageSkipped => () => client.ApplicationMessageSkippedEvent += (_, _) => action(),
            ResilientCallback.PendingCountChanged => () => client.PendingApplicationMessagesCountChangedEvent += (_, _) => action(),
            _ => static () => { },
        };
        subscribe();
    }

    /// <summary>Sets a decision of the application that ends the client.</summary>
    /// <param name="session">The session.</param>
    /// <param name="callback">The callback.</param>
    private static void ConfigureDecision(Session session, ResilientCallback callback)
    {
        var options = session.Options;
        if (callback == ResilientCallback.ShouldRetryConnect)
        {
            options.ReconnectPolicy = MqttReconnectPolicy.Fixed(options.AutoReconnectDelay, 0) with { ShouldRetry = _ => session.Decide() };
        }
        else if (callback == ResilientCallback.ShouldRetryPublish)
        {
            options.ShouldRetryPublish = _ => !session.Decide();
        }
        else if (callback == ResilientCallback.ServerRedirect)
        {
            options.ServerRedirectHandler = (_, _) => session.Decide() ? null : options.ClientOptions;
        }
    }

    /// <summary>Registers an awaited handler.</summary>
    /// <param name="client">The client.</param>
    /// <param name="callback">The callback.</param>
    /// <param name="handler">The handler.</param>
    /// <returns>The registration.</returns>
    private static IDisposable RegisterHandler(IResilientMqttClient client, ResilientCallback callback, Func<ValueTask> handler) => callback switch
    {
        ResilientCallback.Connected => client.RegisterConnectedHandler((_, _) => handler()),
        ResilientCallback.Disconnected => client.RegisterDisconnectedHandler((_, _) => handler()),
        ResilientCallback.ConnectingFailed => client.RegisterConnectingFailedHandler((_, _) => handler()),
        ResilientCallback.ConnectionStateChanged => client.RegisterConnectionStateChangedHandler((_, _) => handler()),
        ResilientCallback.SubscriptionsChanged => client.RegisterSubscriptionsChangedHandler((_, _) => handler()),
        ResilientCallback.SynchronizingSubscriptionsFailed => client.RegisterSynchronizingSubscriptionsFailedHandler((_, _) => handler()),
        ResilientCallback.ApplicationMessageReceived => client.RegisterApplicationMessageReceivedHandler((_, _) => handler()),
        ResilientCallback.InterceptingPublishMessage => client.RegisterInterceptingPublishMessageHandler((_, _) => handler()),
        ResilientCallback.ApplicationMessageProcessed => client.RegisterApplicationMessageProcessedHandler((_, _) => handler()),
        _ => client.RegisterApplicationMessageSkippedHandler((_, _) => handler()),
    };

    /// <summary>Determines whether the client is about to send a packet of a type.</summary>
    /// <param name="args">The inspected packet.</param>
    /// <param name="packetType">The packet type.</param>
    /// <returns><see langword="true"/> for an outbound packet of the type.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsSending(InspectMqttPacketEventArgs args, MqttControlPacketType packetType) =>
        args.Direction == MqttPacketFlowDirection.Outbound && args.Buffer[0] >> PacketTypeOffset == (int)packetType;

    /// <summary>Runs a client whose first callback ends it.</summary>
    private sealed class Session
    {
        /// <summary>The topic of a message that the broker accepts.</summary>
        private const string Topic = "reentrancy/message";

        /// <summary>The topic of a message that the broker refuses.</summary>
        private const string RefusedTopic = "reentrancy/refused";

        /// <summary>What the callback does.</summary>
        private readonly ResilientCallbackAction _action;

        /// <summary>Completes when the callback has returned.</summary>
        private readonly TaskCompletionSource _returned = Support.CreateSignal();

        /// <summary>Completes when the callback has restarted the client.</summary>
        private readonly TaskCompletionSource _restarted = Support.CreateSignal();

        /// <summary>The number of open connections at the broker.</summary>
        private int _connections;

        /// <summary>The number of callbacks.</summary>
        private int _callbacks;

        /// <summary>Initializes a new instance of the <see cref="Session"/> class.</summary>
        /// <param name="broker">The broker.</param>
        /// <param name="action">What the callback does.</param>
        internal Session(LiveMqttBroker broker, ResilientCallbackAction action)
        {
            _action = action;
            Client = Support.CreateClient(new MqttClientFactory().CreateMqttClient());
            Options = Support.CreateOptions(options => options.ClientOptions = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", broker.Port).Build());
            broker.Server.ClientConnectedAsync += _ => CountAsync(1);
            broker.Server.ClientDisconnectedAsync += _ => CountAsync(-1);
            broker.Server.InterceptingPublishAsync += static args =>
            {
                args.Response.ReasonCode = args.ApplicationMessage.Topic == RefusedTopic ? MqttPubAckReasonCode.NotAuthorized : MqttPubAckReasonCode.Success;
                return Task.CompletedTask;
            };
        }

        /// <summary>Gets the client.</summary>
        internal IResilientMqttClient Client { get; }

        /// <summary>Gets the options of the client.</summary>
        internal ResilientMqttClientOptions Options { get; }

        /// <summary>Runs the action in a synchronous callback.</summary>
        internal void Act() => _ = Decide();

        /// <summary>Runs the action in a decision of the application.</summary>
        /// <returns>Always <see langword="true"/>.</returns>
        internal bool Decide()
        {
            if (Interlocked.Increment(ref _callbacks) == 1)
            {
                Execute();
                _ = _returned.TrySetResult();
            }

            return true;
        }

        /// <summary>Runs the action in an awaited handler.</summary>
        /// <returns>A task that completes when the handler returns.</returns>
        internal async ValueTask ActAsync()
        {
            if (Interlocked.Increment(ref _callbacks) != 1)
            {
                return;
            }

            if (_action == ResilientCallbackAction.Stop)
            {
                await Client.StopAsync();
            }
            else
            {
                Execute();
            }

            _ = _returned.TrySetResult();
        }

        /// <summary>Starts the client, waits for the callback and verifies its effect.</summary>
        /// <returns>The test task.</returns>
        internal async Task RunAsync()
        {
            await Client.SubscribeAsync([new() { Topic = Topic }]);
            await Client.StartAsync(Options);
            await EnqueueAsync(RefusedTopic);
            await EnqueueAsync(Topic);
            await _returned.Task.WaitAsync(Support.OperationTimeout);

            if (_action == ResilientCallbackAction.Restart)
            {
                await _restarted.Task.WaitAsync(Support.OperationTimeout);
                await Client.EnqueueAsync(Support.CreateMessage(Topic));
                await Support.WaitUntilAsync(() => Client is { IsConnected: true, PendingApplicationMessagesCount: 0 });
            }

            if (_action != ResilientCallbackAction.Dispose)
            {
                await Client.StopAsync().WaitAsync(Support.OperationTimeout);
                await Assert.That(Client.IsConnected).IsFalse();
                Client.Dispose();
            }

            await Assert.That(Client.IsStarted).IsFalse();
            await Support.WaitUntilAsync(() => Volatile.Read(ref _connections) == 0);
            await Assert.That(() => Client.StartAsync(Options)).Throws<ObjectDisposedException>();
        }

        /// <summary>Queues a message unless the callback ended the client already.</summary>
        /// <param name="topic">The topic.</param>
        /// <returns>A task that completes when the message is queued.</returns>
        private async Task EnqueueAsync(string topic)
        {
            try
            {
                await Client.EnqueueAsync(Support.CreateMessage(topic));
            }
            catch (ObjectDisposedException) when (_action == ResilientCallbackAction.Dispose)
            {
                await Assert.That(Volatile.Read(ref _callbacks)).IsPositive();
            }
        }

        /// <summary>Runs the action without waiting for its end.</summary>
        private void Execute()
        {
            if (_action == ResilientCallbackAction.Dispose)
            {
                Client.Dispose();
            }
            else if (_action == ResilientCallbackAction.Stop)
            {
                _ = Client.StopAsync();
            }
            else
            {
                _ = RestartAsync();
            }
        }

        /// <summary>Stops the client and starts it again.</summary>
        /// <returns>A task that completes when the client is started.</returns>
        private async Task RestartAsync()
        {
            try
            {
                await Client.StopAsync();
                await Client.StartAsync(Options);
                _restarted.SetResult();
            }
            catch (Exception exception)
            {
                _restarted.SetException(exception);
            }
        }

        /// <summary>Counts an open or closed connection.</summary>
        /// <param name="change">The change of the number.</param>
        /// <returns>A completed task.</returns>
        private Task CountAsync(int change)
        {
            _ = Interlocked.Add(ref _connections, change);
            return Task.CompletedTask;
        }
    }
}
