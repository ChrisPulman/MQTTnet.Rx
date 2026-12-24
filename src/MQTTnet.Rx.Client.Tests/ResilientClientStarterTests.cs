// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that subscribers of the same resilient client start it only once.</summary>
[NotInParallel]
public sealed class ResilientClientStarterTests
{
    /// <summary>A second subscriber waits for a start that still loads the storage.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SecondSubscriber_WaitsForTheRunningStartAsync(bool asynchronous)
    {
        var gate = Support.CreateSignal();
        var storage = new ScriptedQueueStorage { LoadGate = gate.Task };
        var clients = Create.ResilientMqttClient().WithResilientClientOptions(Configure);
        var asynchronousClients = Create.ResilientMqttClientSignal().WithResilientClientOptions(Configure);

        var first = GetClientAsync();
        await storage.LoadStarted.Task.WaitAsync(Support.OperationTimeout);
        var second = GetClientAsync();
        gate.SetResult();

        await Assert.That(await second).IsSameReferenceAs(await first);

        void Configure(ResilientMqttClientOptionsBuilder options) =>
            options.WithStorage(storage).WithClientOptions(static client => client.WithTcpServer("127.0.0.1", 1));

        Task<IResilientMqttClient> GetClientAsync() => asynchronous
            ? asynchronousClients.FirstAsync(Support.OperationTimeout)
            : clients.FirstAsync(Support.OperationTimeout);
    }

    /// <summary>A caller that waited for a failed start starts the client itself.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailedStart_IsRepeatedByTheWaitingCallerAsync()
    {
        var client = Substitute.For<IResilientMqttClient>();
        var failure = Support.CreateSignal();
        var startCount = 0;

        var first = ResilientClientStarter.EnsureStartedAsync(client, () => failure.Task, CancellationToken.None);
        var second = ResilientClientStarter.EnsureStartedAsync(client, StartAsync, CancellationToken.None);
        await Assert.That(startCount).IsEqualTo(0);
        failure.SetException(new IOException("scripted load failure"));

        await Assert.That(() => first).Throws<IOException>();
        await second.WaitAsync(Support.OperationTimeout);
        await Assert.That(startCount).IsEqualTo(1);

        Task StartAsync()
        {
            startCount++;
            return Task.CompletedTask;
        }
    }

    /// <summary>A caller can stop waiting for the start of another caller.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Wait_CanBeCanceledAsync()
    {
        var client = Substitute.For<IResilientMqttClient>();
        var release = Support.CreateSignal();

        var first = ResilientClientStarter.EnsureStartedAsync(client, () => release.Task, CancellationToken.None);
        var second = ResilientClientStarter.EnsureStartedAsync(client, static () => Task.CompletedTask, new(true));
        await Assert.That(() => second).Throws<OperationCanceledException>();
        release.SetResult();

        await first.WaitAsync(Support.OperationTimeout);
    }

    /// <summary>A client that another caller started in the meantime is not started again.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StartedClient_IsNotStartedAgainAsync()
    {
        var client = Substitute.For<IResilientMqttClient>();
        _ = client.IsStarted.Returns(false, true);
        var startCount = 0;

        await ResilientClientStarter.EnsureStartedAsync(client, StartAsync, CancellationToken.None);

        await Assert.That(startCount).IsEqualTo(0);

        Task StartAsync()
        {
            startCount++;
            return Task.CompletedTask;
        }
    }
}
