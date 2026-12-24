// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
using MQTTnet.Rx.Client.ResilientClient.Internal;
#endif
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Exceptions;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that starting, stopping and disposing the resilient client never deadlocks or leaks work.</summary>
[NotInParallel]
public sealed class ResilientLifecycleTests
{
    /// <summary>The number of connections of a client that was started twice.</summary>
    private const int RestoredConnectCount = 2;

    /// <summary>The topic of the tests.</summary>
    private const string Topic = "lifecycle/topic";

    /// <summary>Stopping from an awaited callback of the background loops completes.</summary>
    /// <param name="callback">The callback that stops the client.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("ConnectingFailed")]
    [Arguments("ConnectionStateChanged")]
    [Arguments("Connected")]
    [Arguments("SubscriptionsChanged")]
    [Arguments("SynchronizingSubscriptionsFailed")]
    [Arguments("ApplicationMessageReceived")]
    public async Task StopAsync_CompletesInsideAnAwaitedCallbackAsync(string callback)
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        ScriptCallback(transport, callback);
        var stopped = Support.CreateSignal();
        using var registration = RegisterStop(client, callback, stopped);

        await client.SubscribeAsync([new() { Topic = Topic }]);
        await client.StartAsync(Support.CreateOptions());
        await stopped.Task.WaitAsync(Support.OperationTimeout);
        await client.StopAsync().WaitAsync(Support.OperationTimeout);

        await Assert.That(client.IsStarted).IsFalse();
        await Assert.That(client.IsConnected).IsFalse();
    }

    /// <summary>Disposing from a synchronous observer of the maintenance loop completes and releases the transport.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Dispose_CompletesInsideASynchronousObserverAsync()
    {
        using var transport = new ScriptedMqttClient();
        var client = Support.CreateClient(transport);
        var disposed = Support.CreateSignal();
        using var subscription = client.ConnectionStateChanged.Subscribe(args =>
        {
            client.Dispose();
            _ = disposed.TrySetResult();
        });

        await client.StartAsync(Support.CreateOptions());
        await disposed.Task.WaitAsync(Support.OperationTimeout);
        await Support.WaitUntilAsync(() => transport.IsDisposed);

        await Assert.That(client.IsStarted).IsFalse();
    }

    /// <summary>A restart that an observer starts without waiting for it runs after the previous run ended.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Restart_WorksFromASynchronousObserverAsync()
    {
        using var transport = new ScriptedMqttClient
        {
            ConnectHandler = static (_, _) => Task.FromResult(
                new MqttClientConnectResult { ResultCode = MqttClientConnectResultCode.BadUserNameOrPassword }),
        };
        using var client = Support.CreateClient(transport);
        var restarted = Support.CreateSignal();
        Task? restart = null;
        using var subscription = client.ConnectingFailed.Subscribe(args => restart ??= RestartAsync());

        await client.StartAsync(Support.CreateOptions());
        await restarted.Task.WaitAsync(Support.OperationTimeout);
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.StopAsync();

        async Task RestartAsync()
        {
            try
            {
                await client.StopAsync();
                transport.ConnectHandler = null;
                await client.StartAsync(Support.CreateOptions());
                restarted.SetResult();
            }
            catch (Exception exception)
            {
                restarted.SetException(exception);
            }
        }
    }

    /// <summary>Stopping during the storage load prevents the run from starting.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StopAsync_DuringLoadPreventsTheRunAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var release = Support.CreateSignal();
        var storage = new ScriptedQueueStorage(Support.CreateMessage(Topic)) { LoadGate = release.Task };

        var starting = client.StartAsync(Support.CreateOptions(options => options.Storage = storage));
        await storage.LoadStarted.Task.WaitAsync(Support.OperationTimeout);
        var stopping = client.StopAsync();
        release.SetResult();
        await stopping.WaitAsync(Support.OperationTimeout);

        await Assert.That(() => starting.WaitAsync(Support.OperationTimeout)).Throws<OperationCanceledException>();
        await Assert.That(client.IsStarted).IsFalse();
        await Assert.That(transport.ConnectCount).IsEqualTo(0);
        await Assert.That(storage.GetTopics()).IsEqualTo(Topic);
    }

    /// <summary>Disposing during the storage load prevents the run from starting.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Dispose_DuringLoadPreventsTheRunAsync()
    {
        using var transport = new ScriptedMqttClient();
        var client = Support.CreateClient(transport);
        var release = Support.CreateSignal();
        var storage = new ScriptedQueueStorage { LoadGate = release.Task };

        var starting = client.StartAsync(Support.CreateOptions(options => options.Storage = storage));
        await storage.LoadStarted.Task.WaitAsync(Support.OperationTimeout);
        client.Dispose();
        release.SetResult();

        await Assert.That(() => starting.WaitAsync(Support.OperationTimeout)).Throws<ObjectDisposedException>();
        await Assert.That(client.IsStarted).IsFalse();
        await Assert.That(transport.ConnectCount).IsEqualTo(0);
    }

    /// <summary>Disposal waits for a publisher that starts while the maintenance loop ends.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Dispose_EndsAPublisherThatStartsDuringDisposalAsync()
    {
        const string PublisherEnd = "Stopped publishing messages.";
        const int PublisherCount = 2;
        using var transport = new ScriptedMqttClient();
        var logger = new MqttNetEventLogger();
        var endedPublishers = new ConcurrentQueue<string>();
        logger.LogMessagePublished += (_, args) =>
        {
            if (args.LogMessage.Message == PublisherEnd)
            {
                endedPublishers.Enqueue(PublisherEnd);
            }
        };
        var client = ResilientMqttClientFactory.Create(transport, logger);
        await client.StartAsync(Support.CreateOptions());
        await client.SubscribeAsync([new() { Topic = Topic }]);
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count == 1);

        var resubscribing = Support.CreateSignal();
        transport.SubscribeHandler = async (options, token) =>
        {
            _ = resubscribing.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new OperationCanceledException(token);
        };
        transport.SetConnected(false);
        await resubscribing.Task.WaitAsync(Support.OperationTimeout);
        client.Dispose();
        var endCount = endedPublishers.Count;
        var publishedCount = transport.PublishedMessages.Count;

        await Assert.That(endCount).IsEqualTo(PublisherCount);
        await Assert.That(transport.IsDisposed).IsTrue();
        await Assert.That(publishedCount).IsEqualTo(0);
        await Assert.That(client.PendingApplicationMessagesCount).IsEqualTo(0);
    }

    /// <summary>A run that starts on an open connection publishes queued messages.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StartAsync_OnAnOpenConnectionPublishesQueuedMessagesAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.StopAsync(false);

        await client.StartAsync(Support.CreateOptions());
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo(Topic);
        await Assert.That(transport.ConnectCount).IsEqualTo(1);
    }

    /// <summary>An observer that throws after a failed attempt does not remove the reconnect delay.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ConnectingFailedObserverFailure_KeepsTheReconnectDelayAsync()
    {
        using var transport = new ScriptedMqttClient { ConnectHandler = RefuseConnectionAsync };
        using var client = Support.CreateClient(transport);
        client.ConnectingFailedEvent += static (_, _) => throw new InvalidOperationException("scripted observer");

        var timeProvider = new RecordingTimeProvider();
        var delay = TimeSpan.FromHours(1);

        await client.StartAsync(Support.CreateOptions(options =>
        {
            options.AutoReconnectDelay = delay;
            options.TimeProvider = timeProvider;
        }));
        await Support.WaitUntilAsync(() => transport.ConnectCount > 1);
        await client.StopAsync(false);

        await Assert.That(timeProvider.GetDelays()).StartsWith($"{delay}");
    }

    /// <summary>A stop that closes the connection raises a state change.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StopAsync_RaisesConnectionStateChangedAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        List<bool> states = [];
        client.ConnectionStateChangedEvent += (_, _) => states.Add(client.IsConnected);

        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => states.Count == 1);
        await client.StopAsync();

        await Assert.That(string.Join(',', states)).IsEqualTo("True,False");
    }

    /// <summary>A canceled wait for the stop does not cancel the stop.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StopAsync_ContinuesAfterACanceledWaitAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var disconnecting = Support.CreateSignal();
        var release = Support.CreateSignal();
        transport.DisconnectHandler = async (_, _) =>
        {
            disconnecting.SetResult();
            await release.Task;
        };
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => client.IsConnected);

        using var cancellation = new CancellationTokenSource();
        var stopping = client.StopAsync(true, cancellation.Token);
        await disconnecting.Task.WaitAsync(Support.OperationTimeout);
        await cancellation.CancelAsync();
        await Assert.That(async () => await stopping).Throws<OperationCanceledException>();
        release.SetResult();
        await client.StopAsync().WaitAsync(Support.OperationTimeout);

        await Assert.That(client.IsConnected).IsFalse();
        await Assert.That(transport.DisconnectCount).IsEqualTo(1);
    }

    /// <summary>A start during a stop waits until the client has stopped and then starts it again.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StartAsync_WaitsForARunningStopAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var disconnecting = Support.CreateSignal();
        var release = Support.CreateSignal();
        transport.DisconnectHandler = async (_, _) =>
        {
            _ = disconnecting.TrySetResult();
            await release.Task;
        };
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => client.IsConnected);

        var stopping = client.StopAsync();
        await disconnecting.Task.WaitAsync(Support.OperationTimeout);
        var starting = client.StartAsync(Support.CreateOptions());
        var hasWaited = !starting.IsCompleted;
        release.SetResult();
        await Task.WhenAll(stopping, starting).WaitAsync(Support.OperationTimeout);
        await Support.WaitUntilAsync(() => client.IsConnected);

        await Assert.That(hasWaited).IsTrue();
        await Assert.That(client.IsStarted).IsTrue();
        await Assert.That(transport.ConnectCount).IsEqualTo(RestoredConnectCount);
    }

    /// <summary>A failed load keeps the messages that were queued before and allows another start.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StartAsync_KeepsTheQueueWhenTheLoadFailsAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        await client.StartAsync(Support.CreateOptions());
        await client.StopAsync();
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        var storage = new ScriptedQueueStorage { LoadGate = Task.FromException(new IOException("scripted load failure")) };

        await Assert.That(async () => await client.StartAsync(Support.CreateOptions(options => options.Storage = storage))).Throws<IOException>();
        await Assert.That(client.IsStarted).IsFalse();
        await Assert.That(client.PendingApplicationMessagesCount).IsEqualTo(1);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(Support.GetPublishedTopics(transport)).IsEqualTo(Topic);
    }

    /// <summary>A canceled start does not start the client.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StartAsync_CanBeCanceledDuringTheLoadAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        using var cancellation = new CancellationTokenSource();
        var storage = new ScriptedQueueStorage { LoadGate = Support.CreateSignal().Task };

        var starting = client.StartAsync(Support.CreateOptions(options => options.Storage = storage), cancellation.Token);
        await storage.LoadStarted.Task.WaitAsync(Support.OperationTimeout);
        await cancellation.CancelAsync();

        await Assert.That(async () => await starting.WaitAsync(Support.OperationTimeout)).Throws<OperationCanceledException>();
        await Assert.That(client.IsStarted).IsFalse();
        await Assert.That(transport.ConnectCount).IsEqualTo(0);
    }

    /// <summary>A restart inside an awaited callback fails instead of waiting for itself.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StartAsync_InsideTheCallbackThatStoppedTheClientFailsAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var restarted = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = client.RegisterConnectionStateChangedHandler(async (_, _) =>
        {
            if (!client.IsConnected)
            {
                return;
            }

            await client.StopAsync();
            try
            {
                await client.StartAsync(Support.CreateOptions(), CancellationToken.None);
                _ = restarted.TrySetResult(null);
            }
            catch (InvalidOperationException exception)
            {
                _ = restarted.TrySetResult(exception);
            }
        });

        await client.StartAsync(Support.CreateOptions());
        var exception = await restarted.Task.WaitAsync(Support.OperationTimeout);
        await client.StopAsync().WaitAsync(Support.OperationTimeout);

        await Assert.That(exception).IsNotNull();
        await Assert.That(client.IsStarted).IsFalse();
    }

    /// <summary>A stop request after the end of the work is harmless.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task BackgroundOperation_AcceptsAStopRequestAfterItsEndAsync()
    {
        var operation = new BackgroundOperation();
        operation.Dispose();
        operation.RequestStop();

        await Assert.That(operation.IsCompleted).IsTrue();
        await Assert.That(operation.IsStopRequested).IsTrue();
        await Assert.That(operation.StopToken.IsCancellationRequested).IsFalse();
    }

    /// <summary>A message handler can stop or dispose a client that is connected to a real server.</summary>
    /// <param name="disposes">Whether the handler disposes the client.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task MessageHandler_EndsAClientWithARealConnectionAsync(bool disposes)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var client = Support.CreateClient(new MqttClientFactory().CreateMqttClient());
        var ended = Support.CreateSignal();
        var disconnected = Support.CreateSignal();
        var subscribed = Support.CreateSignal();
        broker.Server.ClientDisconnectedAsync += _ => CompleteAsync(disconnected);
        client.SubscriptionsChangedEvent += (_, _) => subscribed.TrySetResult();
        using var registration = client.RegisterApplicationMessageReceivedHandler(async (_, _) =>
        {
            if (disposes)
            {
                client.Dispose();
            }
            else
            {
                await client.StopAsync();
            }

            ended.SetResult();
        });

        await client.StartAsync(new ResilientMqttClientOptionsBuilder().WithClientOptions(options => options.WithTcpServer("127.0.0.1", broker.Port)).Build());
        await client.SubscribeAsync([new() { Topic = Topic }]);
        await subscribed.Task.WaitAsync(Support.OperationTimeout);
        _ = await broker.BridgeClient.PublishAsync(new() { Topic = Topic });
        await ended.Task.WaitAsync(Support.OperationTimeout);
        await disconnected.Task.WaitAsync(Support.OperationTimeout);
        await Support.WaitUntilAsync(() => !client.IsStarted);
        var isConnected = client.IsConnected;
        client.Dispose();

        await Assert.That(isConnected).IsFalse();
    }

    /// <summary>Completes a signal in an event handler.</summary>
    /// <param name="signal">The signal.</param>
    /// <returns>A completed task.</returns>
    private static Task CompleteAsync(TaskCompletionSource signal)
    {
        _ = signal.TrySetResult();
        return Task.CompletedTask;
    }

    /// <summary>Scripts the transport so that a callback is raised.</summary>
    /// <param name="transport">The scripted transport.</param>
    /// <param name="callback">The callback name.</param>
    private static void ScriptCallback(ScriptedMqttClient transport, string callback)
    {
        if (callback == "ConnectingFailed")
        {
            transport.ConnectHandler = RefuseConnectionAsync;
        }
        else if (callback == "Connected")
        {
            transport.ConnectHandler = async (_, _) =>
            {
                await transport.RaiseConnectedAsync();
                return new();
            };
        }
        else if (callback == "SynchronizingSubscriptionsFailed")
        {
            transport.SubscribeHandler = static (_, _) =>
                Task.FromException<MqttClientSubscribeResult>(new MqttCommunicationException("scripted loss"));
        }
        else if (callback == "ApplicationMessageReceived")
        {
            ScriptReceivedMessage(transport);
        }
    }

    /// <summary>Fails a connection attempt.</summary>
    /// <param name="options">The connection options.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The failed attempt.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<MqttClientConnectResult> RefuseConnectionAsync(MqttClientOptions options, CancellationToken cancellationToken) =>
        Task.FromException<MqttClientConnectResult>(new MqttCommunicationException("scripted outage"));

    /// <summary>Delivers a message whose handler blocks the disconnect, like the MQTTnet receive loop does.</summary>
    /// <param name="transport">The scripted transport.</param>
    private static void ScriptReceivedMessage(ScriptedMqttClient transport)
    {
        var delivery = Task.CompletedTask;
        transport.SubscribeHandler = (options, _) =>
        {
            delivery = Task.Run(
                () => transport.RaiseApplicationMessageReceivedAsync(Support.CreateReceivedMessage(Topic)),
                CancellationToken.None);
            return Task.FromResult(Support.CreateSubscribeResult(options, MqttClientSubscribeResultCode.GrantedQoS0));
        };
        transport.DisconnectHandler = (_, _) => delivery;
    }

    /// <summary>Registers a handler that stops the client and waits for the stop.</summary>
    /// <param name="client">The resilient client.</param>
    /// <param name="callback">The callback name.</param>
    /// <param name="stopped">Completes when the handler has stopped the client.</param>
    /// <returns>The registration.</returns>
    private static IDisposable RegisterStop(IResilientMqttClient client, string callback, TaskCompletionSource stopped)
    {
        return callback switch
        {
            "ConnectingFailed" => client.RegisterConnectingFailedHandler((_, _) => StopAsync()),
            "ConnectionStateChanged" => client.RegisterConnectionStateChangedHandler((_, _) => StopAsync()),
            "Connected" => client.RegisterConnectedHandler((_, _) => StopAsync()),
            "SubscriptionsChanged" => client.RegisterSubscriptionsChangedHandler((_, _) => StopAsync()),
            "SynchronizingSubscriptionsFailed" => client.RegisterSynchronizingSubscriptionsFailedHandler((_, _) => StopAsync()),
            _ => client.RegisterApplicationMessageReceivedHandler((_, _) => StopAsync()),
        };

        async ValueTask StopAsync()
        {
            await client.StopAsync();
            _ = stopped.TrySetResult();
        }
    }
}
