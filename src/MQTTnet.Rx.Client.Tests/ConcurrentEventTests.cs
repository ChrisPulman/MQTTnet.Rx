// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.LowLevelClient;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies events that MQTTnet can raise on several threads at the same time.</summary>
public sealed class ConcurrentEventTests
{
    /// <summary>The number of events in each test.</summary>
    private const int Two = 2;

    /// <summary>The longest time to wait for a notification.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The time in which a second thread would reach an observer that is not protected.</summary>
    private static readonly TimeSpan OverlapTime = TimeSpan.FromMilliseconds(100);

    /// <summary>Defines the events under test.</summary>
    public enum EventKind
    {
        /// <summary>The packets of a client.</summary>
        Packet = 0,

        /// <summary>The packets of a low-level client.</summary>
        LowLevelPacket = 1,

        /// <summary>The lost connections of a client.</summary>
        Disconnection = 2,
    }

    /// <summary>Verifies that an event is not lost while the observer handles the one before.</summary>
    /// <param name="kind">The event under test.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(EventKind.Packet)]
    [Arguments(EventKind.LowLevelPacket)]
    [Arguments(EventKind.Disconnection)]
    public async Task BusyObserverReceivesEveryEventAsync(EventKind kind)
    {
        using var source = new EventSource(kind);
        using var entered = new SemaphoreSlim(0);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var subscription = await source.Observe().SubscribeAsync(
            async (_, _) =>
            {
                _ = entered.Release();
                await release.Task;
            },
            CancellationToken.None);

        var first = Task.Run(source.RaiseAsync);
        await Assert.That(await entered.WaitAsync(OperationTimeout)).IsTrue();
        await RunOnNewThreadAsync(source.RaiseAsync).WaitAsync(OperationTimeout);
        release.SetResult();
        await first.WaitAsync(OperationTimeout);

        await Assert.That(await entered.WaitAsync(OperationTimeout)).IsTrue();
    }

    /// <summary>Verifies that a synchronous observer never handles two events at the same time.</summary>
    /// <param name="kind">The event under test.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(EventKind.Packet)]
    [Arguments(EventKind.LowLevelPacket)]
    [Arguments(EventKind.Disconnection)]
    public async Task SynchronousObserverReceivesOneEventAtATimeAsync(EventKind kind)
    {
        using var source = new EventSource(kind);
        using var entered = new SemaphoreSlim(0);
        using var release = new ManualResetEventSlim();
        var active = 0;
        var overlaps = 0;
        using var subscription = source.Watch().Subscribe(args =>
        {
            _ = Interlocked.Add(ref overlaps, Interlocked.Increment(ref active) - 1);
            _ = entered.Release();
            _ = release.Wait(OperationTimeout);
            _ = Interlocked.Decrement(ref active);
        });

        var first = RunOnNewThreadAsync(source.RaiseAsync);
        await Assert.That(await entered.WaitAsync(OperationTimeout)).IsTrue();
        var second = RunOnNewThreadAsync(source.RaiseAsync);
        await Assert.That(await entered.WaitAsync(OverlapTime)).IsFalse();
        release.Set();
        await Task.WhenAll(first, second).WaitAsync(OperationTimeout);

        await Assert.That(overlaps).IsEqualTo(0);
        await Assert.That(entered.CurrentCount).IsEqualTo(1);
    }

    /// <summary>Verifies that an observer which causes another event does not wait for itself.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ObserverCanCauseAnotherEventAsync()
    {
        using var client = new ScriptedMqttClient();
        var recorder = new TopicStreamRecorder<MqttPacketFlowDirection>();
        IObserver<MqttPacketFlowDirection> directions = recorder;
        await using var subscription = await client.ObserveInspectPacket().SubscribeAsync(
            async (packet, _) =>
            {
                directions.OnNext(packet.Direction);
                if (packet.Direction == MqttPacketFlowDirection.Inbound)
                {
                    await RunOnNewThreadAsync(() => client.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Outbound, [1])));
                }
            },
            CancellationToken.None);

        await client.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Inbound, [1])).WaitAsync(OperationTimeout);

        await Assert.That(await recorder.WaitForCountAsync(Two))
            .IsEquivalentTo([MqttPacketFlowDirection.Inbound, MqttPacketFlowDirection.Outbound]);
    }

    /// <summary>Runs an operation on a thread that no other event uses.</summary>
    /// <param name="action">The operation.</param>
    /// <returns>A task that completes with the operation.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static Task RunOnNewThreadAsync(Func<Task> action) =>
        Task.Factory.StartNew(action, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

    /// <summary>Raises one kind of event.</summary>
    /// <param name="kind">The event under test.</param>
    private sealed class EventSource(EventKind kind) : IDisposable
    {
        /// <summary>The client that raises the events.</summary>
        private readonly ScriptedMqttClient _client = new();

        /// <summary>The low-level client that raises the events.</summary>
        private readonly ILowLevelMqttClient _lowLevelClient = Substitute.For<ILowLevelMqttClient>();

        /// <inheritdoc/>
        public void Dispose()
        {
            _client.Dispose();
            _lowLevelClient.Dispose();
        }

        /// <summary>Observes the events asynchronously.</summary>
        /// <returns>The events.</returns>
        public IObservableAsync<EventArgs> Observe() => kind switch
        {
            EventKind.Packet => _client.ObserveInspectPacket().Select(static EventArgs (value) => value),
            EventKind.LowLevelPacket => _lowLevelClient.ObserveInspectPacket().Select(static EventArgs (value) => value),
            _ => _client.ObserveDisconnected().Select(static EventArgs (value) => value),
        };

        /// <summary>Observes the events synchronously.</summary>
        /// <returns>The events.</returns>
        public IObservable<EventArgs> Watch() => kind switch
        {
            EventKind.Packet => _client.InspectPacket().Select(static EventArgs (value) => value),
            EventKind.LowLevelPacket => _lowLevelClient.InspectPacket().Select(static EventArgs (value) => value),
            _ => _client.Disconnected().Select(static EventArgs (value) => value),
        };

        /// <summary>Raises the event.</summary>
        /// <returns>A task that completes when the handlers returned.</returns>
        public Task RaiseAsync()
        {
            var packet = new InspectMqttPacketEventArgs(MqttPacketFlowDirection.Inbound, [1]);
            if (kind != EventKind.LowLevelPacket)
            {
                return kind == EventKind.Packet ? _client.RaiseInspectPacketAsync(packet) : _client.RaiseDisconnectedAsync();
            }

            _lowLevelClient.InspectPacketAsync += Raise.Event<Func<InspectMqttPacketEventArgs, Task>>(packet);
            return Task.CompletedTask;
        }
    }
}
