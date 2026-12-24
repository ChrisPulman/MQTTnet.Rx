// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Starts resilient MQTT clients, one attempt at a time for each client.</summary>
internal static class ResilientClientStarter
{
    /// <summary>Holds the lock of each client without extending its lifetime.</summary>
    private static readonly ConditionalWeakTable<IResilientMqttClient, SemaphoreSlim> Gates = [];

    /// <summary>Starts a client unless it is started already. A start in progress is awaited.</summary>
    /// <param name="client">The client to start.</param>
    /// <param name="startAsync">Starts the client.</param>
    /// <param name="cancellationToken">Cancels the wait for a start in progress.</param>
    /// <returns>The started client.</returns>
    /// <exception cref="OperationCanceledException">The wait was cancelled.</exception>
    internal static async Task<IResilientMqttClient> EnsureStartedAsync(
        IResilientMqttClient client,
        Func<Task> startAsync,
        CancellationToken cancellationToken)
    {
        // A callback of the start can use the client again, so a started client must not wait for the lock.
        if (client.IsStarted)
        {
            return client;
        }

        var gate = Gates.GetValue(client, static _ => new(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!client.IsStarted)
            {
                await startAsync().ConfigureAwait(false);
            }

            return client;
        }
        finally
        {
            _ = gate.Release();
        }
    }
}
