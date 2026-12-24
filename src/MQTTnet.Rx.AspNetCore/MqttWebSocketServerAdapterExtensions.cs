// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.AspNetCore.Reactive;
#else
namespace MQTTnet.Rx.AspNetCore;
#endif

/// <summary>Provides reactive forms of the WebSocket server adapter.</summary>
public static class MqttWebSocketServerAdapterExtensions
{
    /// <summary>Provides connection handling for a WebSocket server adapter.</summary>
    /// <param name="adapter">The adapter of a running broker.</param>
    extension(MqttWebSocketServerAdapter adapter)
    {
        /// <summary>Serves an accepted WebSocket until its MQTT connection ends.</summary>
        /// <param name="webSocket">The accepted WebSocket.</param>
        /// <param name="httpContext">The request that opened the WebSocket.</param>
        /// <returns>A cold sequence that emits when the connection has ended.</returns>
        /// <remarks>Disposing the subscription aborts the WebSocket.</remarks>
        public IObservable<RxVoid> RunConnection(WebSocket webSocket, HttpContext httpContext)
        {
            ArgumentNullException.ThrowIfNull(webSocket);
            ArgumentNullException.ThrowIfNull(httpContext);
            return SignalFactory.FromAsync(cancellationToken => RunAsync(adapter, webSocket, httpContext, cancellationToken));
        }

        /// <summary>Serves an accepted WebSocket until its MQTT connection ends.</summary>
        /// <param name="webSocket">The accepted WebSocket.</param>
        /// <param name="httpContext">The request that opened the WebSocket.</param>
        /// <returns>A cold asynchronous sequence that emits when the connection has ended.</returns>
        /// <remarks>Disposing the subscription aborts the WebSocket.</remarks>
        public IObservableAsync<RxVoid> ObserveRunConnection(WebSocket webSocket, HttpContext httpContext)
        {
            ArgumentNullException.ThrowIfNull(webSocket);
            ArgumentNullException.ThrowIfNull(httpContext);
            return SignalAsync.FromAsync(cancellationToken =>
                new ValueTask<RxVoid>(RunAsync(adapter, webSocket, httpContext, cancellationToken)));
        }
    }

    /// <summary>Serves a WebSocket and reports the end of its connection.</summary>
    /// <param name="adapter">The adapter of a running broker.</param>
    /// <param name="webSocket">The accepted WebSocket.</param>
    /// <param name="httpContext">The request that opened the WebSocket.</param>
    /// <param name="cancellationToken">Aborts the WebSocket.</param>
    /// <returns>A task that produces the end of the connection.</returns>
    private static async Task<RxVoid> RunAsync(
        MqttWebSocketServerAdapter adapter,
        WebSocket webSocket,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        await MqttWebSocketConnection.RunAsync(adapter, webSocket, httpContext, cancellationToken).ConfigureAwait(false);
        return RxVoid.Default;
    }
}
