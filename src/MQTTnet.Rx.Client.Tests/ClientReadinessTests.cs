// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies when resilient clients are reported as ready.</summary>
public sealed class ClientReadinessTests
{
    /// <summary>The number of connections of a client that connects again.</summary>
    private const int Connections = 2;

    /// <summary>The longest time to wait for a client.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a client which connects while its handlers are attached is reported.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ConnectionDuringTheSubscriptionIsReportedAsync(bool asynchronous)
    {
        using var client = Substitute.For<IResilientMqttClient>();
        var isConnected = false;
        _ = client.IsConnected.Returns(_ => isConnected);
        var connected = new ScriptedObservable<MqttClientConnectedEventArgs>((_, _) =>
        {
            isConnected = true;
            return Substitute.For<IDisposable>();
        });
        _ = client.Connected.Returns(connected);
        _ = client.ConnectedAsyncObservable.Returns(connected.ToAsyncSource());
        var clients = Signal.Emit(client);

        var ready = await (asynchronous ? clients.ToAsyncSource().WhenReady().ToObservable() : clients.WhenReady())
            .FirstAsync(OperationTimeout);

        await Assert.That(ready).IsSameReferenceAs(client);
    }

    /// <summary>Verifies that a failed client sequence is started again.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task FailedClientSequenceIsStartedAgainAsync(bool asynchronous)
    {
        using var client = Substitute.For<IResilientMqttClient>();
        _ = client.IsConnected.Returns(true);
        var clients = new ScriptedObservable<IResilientMqttClient>((attempt, observer) =>
        {
            if (attempt == 1)
            {
                observer.OnError(new InvalidOperationException("start"));
            }
            else
            {
                observer.OnNext(client);
            }

            return Substitute.For<IDisposable>();
        });

        var ready = await (asynchronous ? clients.ToAsyncSource().WhenReady().ToObservable() : clients.WhenReady())
            .FirstAsync(OperationTimeout);

        await Assert.That(ready).IsSameReferenceAs(client);
    }

    /// <summary>Verifies that every subscriber receives a client that is connected already.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LaterSubscriberReceivesTheConnectedClientAsync(bool asynchronous)
    {
        using var client = Substitute.For<IResilientMqttClient>();
        _ = client.IsConnected.Returns(true);
        var clients = Signal.Emit(client);
        var ready = asynchronous ? clients.ToAsyncSource().WhenReady().ToObservable() : clients.WhenReady();
        using var first = ready.Subscribe(static _ => { });

        await Assert.That(await ready.FirstAsync(OperationTimeout)).IsSameReferenceAs(client);
    }

    /// <summary>Verifies that connections are reported after the client sequence completed.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ReconnectionsOfACompletedSequenceAreReportedAsync()
    {
        using var client = Substitute.For<IResilientMqttClient>();
        using var connected = new TestSignal<MqttClientConnectedEventArgs>();
        _ = client.Connected.Returns(connected);
        var recorder = new TopicStreamRecorder<IResilientMqttClient>();
        using var subscription = Signal.Emit(client).WhenReady().Subscribe(recorder);

        connected.OnNext(new(new()));
        connected.OnNext(new(new()));

        await Assert.That(recorder.Values.Length).IsEqualTo(Connections);
    }
}
