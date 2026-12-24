// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.WebSockets;
using MQTTnet.Exceptions;
using Microsoft.AspNetCore.Http;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.AspNetCore.Reactive;
#else
namespace MQTTnet.Rx.AspNetCore;
#endif

/// <summary>Serves WebSockets with the MQTT server adapter.</summary>
internal static class MqttWebSocketConnection
{
    /// <summary>Serves an accepted WebSocket until its MQTT connection ends.</summary>
    /// <param name="adapter">The adapter of a running broker.</param>
    /// <param name="webSocket">The accepted WebSocket.</param>
    /// <param name="httpContext">The request that opened the WebSocket.</param>
    /// <param name="cancellationToken">Aborts the WebSocket.</param>
    /// <returns>A task that represents the connection.</returns>
    /// <remarks>
    /// The broker reports its own failures to its logger. Only closing the WebSocket can fail here, for example because the
    /// client disconnected and did not wait for the WebSocket to close. The connection has ended in both cases.
    /// </remarks>
    internal static async Task RunAsync(
        MqttWebSocketServerAdapter adapter,
        WebSocket webSocket,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        await using var registration = cancellationToken
            .UnsafeRegister(static state => ((WebSocket)state!).Abort(), webSocket)
            .ConfigureAwait(false);
        try
        {
            await adapter.RunWebSocketConnectionAsync(webSocket, httpContext).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is MqttCommunicationException or OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine(exception);
        }
    }
}
