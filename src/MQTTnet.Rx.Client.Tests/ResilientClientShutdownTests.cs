// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Rx.Client.Tests.Helpers;
using MQTTnet.Server;
using NSubstitute;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that a resilient client says goodbye to the broker and keeps its stored messages.</summary>
[NotInParallel]
public sealed class ResilientClientShutdownTests
{
    /// <summary>The topic of the tests.</summary>
    private const string Topic = "shutdown/topic";

    /// <summary>A shared client sends a DISCONNECT packet when its last subscriber leaves.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SharedClient_LeavesWithADisconnectPacketAsync(bool asynchronous)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var disconnected = new TaskCompletionSource<MqttClientDisconnectType>(TaskCreationOptions.RunContinuationsAsynchronously);
        broker.Server.ClientDisconnectedAsync += args =>
        {
            _ = disconnected.TrySetResult(args.DisconnectType);
            return Task.CompletedTask;
        };

        // FirstAsync ends the subscription as soon as the connected client arrives.
        _ = asynchronous
            ? await Create.ResilientMqttClientSignal().WithResilientClientOptions(Configure).WhenReady().FirstAsync(Support.OperationTimeout)
            : await Create.ResilientMqttClient().WithResilientClientOptions(Configure).WhenReady().FirstAsync(Support.OperationTimeout);

        await Assert.That(await disconnected.Task.WaitAsync(Support.OperationTimeout)).IsEqualTo(MqttClientDisconnectType.Clean);

        void Configure(ResilientMqttClientOptionsBuilder options) =>
            options.WithClientOptions(client => client.WithTcpServer("127.0.0.1", broker.Port));
    }

    /// <summary>A shared client that was never started is only disposed.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task UnusedSharedClient_IsNotStoppedAsync()
    {
        using var client = Substitute.For<IResilientMqttClient>();

        await ClientShutdown.StopAsync(client);

        await client.DidNotReceive().StopAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A shared client that fails to stop is still disposed.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailedStop_StillDisposesTheSharedClientAsync()
    {
        using var client = Substitute.For<IResilientMqttClient>();
        _ = client.IsStarted.Returns(true);
        _ = client.StopAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("failed")));
        var lifetime = new Create.SharedClientLifetime<IResilientMqttClient>(() => client, ClientShutdown.StopAsync);

        lifetime.Acquire().Release();

        await client.Received(1).StopAsync(true, Arg.Any<CancellationToken>());
        client.Received(1).Dispose();
    }

    /// <summary>A handler that stops and then disposes the client keeps the DISCONNECT packet of the stop.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DisposeAfterStop_KeepsTheDisconnectPacketAsync()
    {
        using var transport = new ScriptedMqttClient();
        var client = Support.CreateClient(transport);
        using var registration = client.RegisterApplicationMessageProcessedHandler(async (_, _) =>
        {
            await client.StopAsync();
            client.Dispose();
        });

        await client.StartAsync(Support.CreateOptions());
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        await Support.WaitUntilAsync(() => transport.IsDisposed);

        await Assert.That(transport.DisconnectCount).IsEqualTo(1);
    }

    /// <summary>A clean stop closes a connection that an earlier stop left open.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task CleanStop_ClosesAConnectionThatWasLeftOpenAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => client.IsConnected);

        await client.StopAsync(false);
        var disconnectCount = transport.DisconnectCount;
        await client.StopAsync();
        await client.StopAsync();

        await Assert.That(disconnectCount).IsEqualTo(0);
        await Assert.That(transport.DisconnectCount).IsEqualTo(1);
        await Assert.That(client.IsConnected).IsFalse();
    }

    /// <summary>A stop that interrupts the last allowed attempt keeps the stored message for the next start.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StopDuringThePublication_KeepsTheStoredMessageAsync()
    {
        var publishing = Support.CreateSignal();
        var processed = Support.CreateSignal();
        var interruption = new TaskCompletionSource<MqttClientPublishResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var transport = new ScriptedMqttClient { PublishHandler = (_, _) => InterruptAsync() };
        transport.DisconnectHandler = async (_, token) =>
        {
            // MQTTnet fails the open requests while it closes the connection.
            transport.SetConnected(false);
            interruption.SetException(new MqttClientDisconnectedException(new MqttCommunicationException("closed")));
            await processed.Task.WaitAsync(Support.OperationTimeout, token);
        };
        using var client = Support.CreateClient(transport);
        client.ApplicationMessageProcessedEvent += (_, _) => processed.TrySetResult();
        var storage = new ScriptedQueueStorage();

        await client.StartAsync(Support.CreateOptions(options =>
        {
            options.Storage = storage;
            options.MaxPublishAttempts = 1;
        }));
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        await publishing.Task.WaitAsync(Support.OperationTimeout);
        await client.StopAsync();

        await Assert.That(storage.GetTopics()).IsEqualTo(Topic);

        Task<MqttClientPublishResult> InterruptAsync()
        {
            publishing.SetResult();
            return interruption.Task;
        }
    }
}
