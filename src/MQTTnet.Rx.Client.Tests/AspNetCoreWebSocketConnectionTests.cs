// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.WebSockets;
using MQTTnet.AspNetCore;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.AspNetCore.Reactive;
#else
using MQTTnet.Rx.AspNetCore;
#endif
using Microsoft.AspNetCore.Http;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies how a WebSocket connection ends when the WebSocket does not close properly.</summary>
public sealed class AspNetCoreWebSocketConnectionTests
{
    /// <summary>Verifies that a connection ends normally although the peer does not finish the close handshake.</summary>
    /// <param name="isTimeout">Whether the peer does not answer in time.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RunConnection_EndsWithoutCloseHandshakeAsync(bool isTimeout)
    {
        Exception failure = isTimeout ? new OperationCanceledException() : new WebSocketException("The peer is gone.");
        using var adapter = CreateAdapter(static channel => channel.DisconnectAsync(CancellationToken.None));
        using var synchronous = new FailingWebSocket(failure);
        using var asynchronous = new FailingWebSocket(failure);

        var first = await adapter.RunConnection(synchronous, new DefaultHttpContext()).FirstAsync(ServerTestSupport.Timeout);
        var second = await adapter.ObserveRunConnection(asynchronous, new DefaultHttpContext()).FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(first).IsEqualTo(second);
    }

    /// <summary>Verifies that a failure of the broker is reported.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RunConnection_ReportsBrokerFailureAsync()
    {
        using var adapter = CreateAdapter(static _ => throw new InvalidOperationException("The broker failed."));
        using var webSocket = new FailingWebSocket(new WebSocketException("The peer is gone."));

        await Assert.That(async () => await adapter.RunConnection(webSocket, new DefaultHttpContext())
                .FirstAsync(ServerTestSupport.Timeout))
            .Throws<InvalidOperationException>();
    }

    /// <summary>Creates an adapter with a scripted broker.</summary>
    /// <param name="handler">Handles a connection.</param>
    /// <returns>The adapter.</returns>
    private static MqttWebSocketServerAdapter CreateAdapter(Func<Adapter.IMqttChannelAdapter, Task> handler) =>
        new() { ClientHandler = handler };

    /// <summary>Represents an open WebSocket whose peer does not close it.</summary>
    /// <param name="failure">The failure of the close handshake.</param>
    private sealed class FailingWebSocket(Exception failure) : WebSocket
    {
        /// <inheritdoc/>
        public override WebSocketCloseStatus? CloseStatus => null;

        /// <inheritdoc/>
        public override string? CloseStatusDescription => null;

        /// <inheritdoc/>
        public override WebSocketState State => WebSocketState.Open;

        /// <inheritdoc/>
        public override string? SubProtocol => null;

        /// <inheritdoc/>
        public override void Abort()
        {
        }

        /// <inheritdoc/>
        public override Task CloseAsync(
            WebSocketCloseStatus closeStatus,
            string? statusDescription,
            CancellationToken cancellationToken) => Task.FromException(failure);

        /// <inheritdoc/>
        public override Task CloseOutputAsync(
            WebSocketCloseStatus closeStatus,
            string? statusDescription,
            CancellationToken cancellationToken) => Task.CompletedTask;

        /// <inheritdoc/>
        public override void Dispose()
        {
        }

        /// <inheritdoc/>
        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken) =>
            Task.FromResult(new WebSocketReceiveResult(0, WebSocketMessageType.Close, true));

        /// <inheritdoc/>
        public override Task SendAsync(
            ArraySegment<byte> buffer,
            WebSocketMessageType messageType,
            bool endOfMessage,
            CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
