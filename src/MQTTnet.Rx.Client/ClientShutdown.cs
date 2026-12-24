// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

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
    internal static async Task DisconnectAsync(IMqttClient client)
    {
        if (!client.IsConnected)
        {
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(DisconnectTimeout);
            await client.DisconnectAsync(new(), timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The MQTT client was closed without an orderly disconnect: {0}", exception);
        }
    }
}
