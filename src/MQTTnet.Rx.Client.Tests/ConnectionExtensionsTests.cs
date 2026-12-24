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

/// <summary>Tests resilient client asynchronous observable connection extensions.</summary>
public class ConnectionExtensionsTests
{
    /// <summary>The longest time to wait for a result.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Tests that ObserveApplicationMessageProcessed emits processed message events.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveApplicationMessageProcessed_EmitsProcessedEventAsync()
    {
        // Arrange
        using var mockClient = new MockResilientMqttClient();

        // Act
        var processedMessageTask = mockClient.ObserveApplicationMessageProcessed()
            .FirstAsync(OperationTimeout);

        await mockClient.SimulateApplicationMessageProcessedAsync();
        var processedMessage = await processedMessageTask;

        // Assert
        await Assert.That(processedMessage.ApplicationMessage.ApplicationMessage?.Topic).IsEqualTo("processed/topic");
    }

    /// <summary>Tests that WhenReady emits the resilient client after a connection event.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task WhenReady_AsyncObservableEmitsConnectedClientAsync()
    {
        // Arrange
        using var mockClient = new MockResilientMqttClient();

        // Act
        var readyClientTask = SignalAsync.Return<IResilientMqttClient>(mockClient)
            .WhenReady()
            .FirstAsync(OperationTimeout);

        await mockClient.SimulateConnectedAsync();
        var readyClient = await readyClientTask;

        // Assert
        await Assert.That(readyClient).IsSameReferenceAs(mockClient);
    }

    /// <summary>A client that connects while WhenReady subscribes to it is emitted.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task WhenReady_EmitsAClientThatConnectsDuringTheSubscriptionAsync(bool asynchronous)
    {
        using var connected = new TestSignal<MqttClientConnectedEventArgs>();
        using var disconnected = new TestSignal<MqttClientDisconnectedEventArgs>();
        using var client = Substitute.For<IResilientMqttClient>();
        _ = client.Disconnected.Returns(disconnected);
        var isConnected = false;
        _ = client.IsConnected.Returns(_ => isConnected);
        _ = client.Connected.Returns(connected).AndDoes(_ => isConnected = true);
        _ = client.ConnectedAsyncObservable.Returns(connected.ToAsyncSource()).AndDoes(_ => isConnected = true);

        var ready = asynchronous
            ? await SignalAsync.Return(client).WhenReady().FirstAsync(TimeSpan.FromSeconds(1))
            : await Signal.Emit(client).WhenReady().FirstAsync(TimeSpan.FromSeconds(1));

        await Assert.That(ready).IsSameReferenceAs(client);
    }
}
