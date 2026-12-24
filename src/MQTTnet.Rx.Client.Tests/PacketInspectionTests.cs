// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Rx.Client.Tests.Helpers;
using MQTTnet.Server;
using NSubstitute;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that packet inspection does not disturb the connection.</summary>
public sealed class PacketInspectionTests
{
    /// <summary>The longest time to wait for the broker.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Verifies that an inspection of a connected client starts with its next connection.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ConnectedClientStaysConnectedAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        using var client = new MqttClientFactory().CreateMqttClient();
        var options = CreateOptions(broker.Port);
        _ = await client.ConnectAsync(options);
        await client.PingAsync();
        ConcurrentQueue<InspectMqttPacketEventArgs> packets = new();
        ConcurrentQueue<InspectMqttPacketEventArgs> later = new();

        using var subscription = client.InspectPacket().Subscribe(packets.Enqueue);
        await client.PingAsync();
        await client.PingAsync();
        await Assert.That(client.IsConnected).IsTrue();
        await Assert.That(packets).IsEmpty();

        await DisconnectAsync(broker.Server, client);
        _ = await client.ConnectAsync(options);
        await Assert.That(packets).IsNotEmpty();

        await using var laterSubscription = await client.ObserveInspectPacket().SubscribeAsync(
            (packet, _) =>
            {
                later.Enqueue(packet);
                return ValueTask.CompletedTask;
            },
            CancellationToken.None);
        await client.PingAsync();
        await Assert.That(client.IsConnected).IsTrue();
        await Assert.That(later).IsNotEmpty();
    }

    /// <summary>Verifies that the first packets are seen when the inspection is part of the pipeline.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PipelineSeesTheFirstPacketsAsync(bool asynchronous)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        ConcurrentQueue<InspectMqttPacketEventArgs> packets = new();
        var options = CreateOptions(broker.Port);
        var clients = asynchronous
            ? Create.MqttClientSignal().WithPacketInspection(packets.Enqueue).WithClientOptions(options).ToObservable()
            : Create.MqttClient().WithPacketInspection(packets.Enqueue).WithClientOptions(options);

        var client = await clients.FirstAsync(OperationTimeout);

        await Assert.That(client).IsNotNull();
        await Assert.That(packets.TryDequeue(out var connect)).IsTrue();
        await Assert.That(connect!.Direction).IsEqualTo(MqttPacketFlowDirection.Outbound);
        await Assert.That(packets.TryDequeue(out var acknowledge)).IsTrue();
        await Assert.That(acknowledge!.Direction).IsEqualTo(MqttPacketFlowDirection.Inbound);
    }

    /// <summary>Verifies that a client is inspected once and only during the subscription.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ClientIsInspectedOnceAsync()
    {
        using var client = Substitute.For<IMqttClient>();
        using var resilient = Substitute.For<IResilientMqttClient>();
        _ = resilient.InternalClient.Returns(client);
        var observer = new CountingObserver();
        var packet = new InspectMqttPacketEventArgs(MqttPacketFlowDirection.Inbound, [1]);
        using var clients = new TestSignal<IResilientMqttClient>();
        using var rawClients = new TestSignal<IMqttClient>();
        List<IResilientMqttClient> emitted = [];
        var subscriptions = new[]
        {
            clients.WithPacketInspection(observer).Subscribe(emitted.Add),
            clients.WithPacketInspection(observer.OnNext).Subscribe(emitted.Add),
            clients.ToAsyncSource().WithPacketInspection(observer).ToObservable().Subscribe(emitted.Add),
            clients.ToAsyncSource().WithPacketInspection(observer.OnNext).ToObservable().Subscribe(emitted.Add),
            rawClients.WithPacketInspection(observer).Subscribe(static _ => { }),
            rawClients.ToAsyncSource().WithPacketInspection(observer).ToObservable().Subscribe(static _ => { }),
        };

        clients.OnNext(resilient);
        clients.OnNext(resilient);
        rawClients.OnNext(client);
        client.InspectPacketAsync += Raise.Event<Func<InspectMqttPacketEventArgs, Task>>(packet);
        await Assert.That(observer.Count).IsEqualTo(subscriptions.Length);
        foreach (var subscription in subscriptions)
        {
            subscription.Dispose();
        }

        client.InspectPacketAsync += Raise.Event<Func<InspectMqttPacketEventArgs, Task>>(packet);
        await Assert.That(observer.Count).IsEqualTo(subscriptions.Length);
        await Assert.That(emitted).Contains(resilient);
    }

    /// <summary>Verifies that a waiting inspection can be cancelled.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task WaitingInspectionCanBeCancelledAsync()
    {
        using var client = Substitute.For<IMqttClient>();
        _ = client.IsConnected.Returns(true);
        var observer = new CountingObserver();
        var first = client.InspectPacket().Subscribe(observer);
        var second = client.InspectPacket().Subscribe(observer);
        var connecting = new MqttClientConnectingEventArgs(new());

        first.Dispose();
        second.Dispose();
        using var remaining = client.InspectPacket().Subscribe(observer);
        client.ConnectingAsync += Raise.Event<Func<MqttClientConnectingEventArgs, Task>>(connecting);
        client.InspectPacketAsync += Raise.Event<Func<InspectMqttPacketEventArgs, Task>>(new InspectMqttPacketEventArgs(MqttPacketFlowDirection.Inbound, [1]));

        await Assert.That(observer.Count).IsEqualTo(1);
    }

    /// <summary>Verifies the argument checks.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ArgumentsAreCheckedAsync()
    {
        var clients = Signal.Empty<IMqttClient>();

        await Assert.That(() => clients.WithPacketInspection((IObserver<InspectMqttPacketEventArgs>)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => clients.WithPacketInspection((Action<InspectMqttPacketEventArgs>)null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => ((IObservable<IMqttClient>)null!).WithPacketInspection(static _ => { })).Throws<ArgumentNullException>();
    }

    /// <summary>Creates options for a broker on the loopback interface.</summary>
    /// <param name="port">The port.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptions CreateOptions(int port) => new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", port).Build();

    /// <summary>Disconnects a client and waits until the broker has released its session.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="client">The client.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The broker releases sessions by client identifier. A client that connects again before the release would lose its new
    /// session.
    /// </remarks>
    private static async Task DisconnectAsync(MqttServer server, IMqttClient client)
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.ClientDisconnectedAsync += eventArgs =>
        {
            if (eventArgs.ClientId == client.Options.ClientId)
            {
                _ = released.TrySetResult();
            }

            return Task.CompletedTask;
        };
        await client.DisconnectAsync();
        await released.Task.WaitAsync(OperationTimeout);
    }

    /// <summary>Counts packets.</summary>
    private sealed class CountingObserver : IObserver<InspectMqttPacketEventArgs>
    {
        /// <summary>Gets the number of packets.</summary>
        public int Count { get; private set; }

        /// <inheritdoc/>
        public void OnCompleted()
        {
        }

        /// <inheritdoc/>
        public void OnError(Exception error)
        {
        }

        /// <inheritdoc/>
        public void OnNext(InspectMqttPacketEventArgs value) => Count++;
    }
}
