// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Ends the connections of clients that are no longer used.</summary>
internal static class ClientShutdown
{
    /// <summary>The longest time for an orderly disconnect.</summary>
    private static readonly TimeSpan DisconnectTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Tells the broker that the client leaves, so that it does not publish the last will.</summary>
    /// <param name="client">The client.</param>
    /// <returns>A task that completes when the connection is closed or after a time limit.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task DisconnectAsync(IMqttClient client) =>
        client.IsConnected ? CloseAsync(client.DisconnectAsync) : Task.CompletedTask;

    /// <summary>Tells the broker that the client leaves, so that it does not publish the last will.</summary>
    /// <param name="client">The client.</param>
    /// <returns>A task that completes when the client stopped or after a time limit.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task StopAsync(IResilientMqttClient client) =>
        client.IsStarted || client.IsConnected ? CloseAsync((_, cancellationToken) => client.StopAsync(true, cancellationToken)) : Task.CompletedTask;

    /// <summary>Closes a client within a time limit.</summary>
    /// <param name="closeAsync">Closes the client.</param>
    /// <returns>A task that completes when the client is closed or after a time limit.</returns>
    private static async Task CloseAsync(Func<MqttClientDisconnectOptions, CancellationToken, Task> closeAsync)
    {
        try
        {
            using var timeout = new CancellationTokenSource(DisconnectTimeout);
            await closeAsync(new(), timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The MQTT client was closed without an orderly disconnect: {0}", exception);
        }
    }
}
