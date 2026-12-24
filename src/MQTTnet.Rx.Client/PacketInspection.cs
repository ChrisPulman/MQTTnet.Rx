// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Attaches packet handlers to clients without breaking an active connection.</summary>
/// <remarks>MQTTnet ends the connection when the first handler is attached while it waits for a packet. A client that was
/// connected without any handler therefore gets its handlers before the next connection. Afterwards one handler stays
/// attached, so that others can come and go at any time.</remarks>
internal static class PacketInspection
{
    /// <summary>Holds the state of each inspected client.</summary>
    private static readonly ConditionalWeakTable<IMqttClient, Inspector> Inspectors = [];

    /// <summary>Attaches a handler now or before the next connection.</summary>
    /// <param name="client">The client to inspect.</param>
    /// <param name="handler">Receives the packets.</param>
    internal static void Attach(IMqttClient client, Func<InspectMqttPacketEventArgs, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(client);
        GetInspector(client).Attach(handler);
    }

    /// <summary>Detaches a handler.</summary>
    /// <param name="client">The inspected client.</param>
    /// <param name="handler">The handler to detach.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Detach(IMqttClient client, Func<InspectMqttPacketEventArgs, Task> handler) =>
        GetInspector(client).Detach(handler);

    /// <summary>Gets the state of a client.</summary>
    /// <param name="client">The client.</param>
    /// <returns>The state.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Inspector GetInspector(IMqttClient client) =>
        Inspectors.GetValue(client, static value => new(value));

    /// <summary>Manages the packet handlers of one client.</summary>
    /// <param name="client">The client.</param>
    private sealed class Inspector(IMqttClient client)
    {
        /// <summary>Guards the state.</summary>
#if NET9_0_OR_GREATER
        private readonly Lock _gate = new();
#else
        private readonly object _gate = new();
#endif

        /// <summary>The handlers that wait for the next connection.</summary>
        private readonly List<Func<InspectMqttPacketEventArgs, Task>> _waiting = [];

        /// <summary>One after a handler was attached that stays for the lifetime of the client.</summary>
        private int _isReady;

        /// <summary>Attaches a handler now or before the next connection.</summary>
        /// <param name="handler">The handler.</param>
        internal void Attach(Func<InspectMqttPacketEventArgs, Task> handler)
        {
            lock (_gate)
            {
                if (Volatile.Read(ref _isReady) == 0 && client.IsConnected)
                {
                    if (_waiting.Count == 0)
                    {
                        client.ConnectingAsync += OnConnectingAsync;
                    }

                    _waiting.Add(handler);
                    return;
                }

                Prepare();
                client.InspectPacketAsync += handler;
            }
        }

        /// <summary>Detaches a handler.</summary>
        /// <param name="handler">The handler.</param>
        internal void Detach(Func<InspectMqttPacketEventArgs, Task> handler)
        {
            lock (_gate)
            {
                if (!_waiting.Remove(handler))
                {
                    client.InspectPacketAsync -= handler;
                }
                else if (_waiting.Count == 0)
                {
                    client.ConnectingAsync -= OnConnectingAsync;
                }
            }
        }

        /// <summary>Receives a packet without using it.</summary>
        /// <param name="args">The packet.</param>
        /// <returns>A completed task.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Task IgnoreAsync(InspectMqttPacketEventArgs args) => Task.CompletedTask;

        /// <summary>Attaches the waiting handlers before the client opens a connection.</summary>
        /// <param name="args">The event data.</param>
        /// <returns>A completed task.</returns>
        private Task OnConnectingAsync(MqttClientConnectingEventArgs args)
        {
            lock (_gate)
            {
                client.ConnectingAsync -= OnConnectingAsync;
                Prepare();
                foreach (var handler in _waiting)
                {
                    client.InspectPacketAsync += handler;
                }

                _waiting.Clear();
            }

            return Task.CompletedTask;
        }

        /// <summary>Attaches the handler that stays for the lifetime of the client.</summary>
        private void Prepare()
        {
            if (Interlocked.Exchange(ref _isReady, 1) == 0)
            {
                client.InspectPacketAsync += IgnoreAsync;
            }
        }
    }
}
