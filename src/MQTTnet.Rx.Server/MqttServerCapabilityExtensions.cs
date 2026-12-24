// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Controls what a broker tells its clients in the connection acknowledgement.</summary>
public static class MqttServerCapabilityExtensions
{
    /// <summary>Provides connection-acknowledgement features for an MQTT server.</summary>
    /// <param name="server">The server.</param>
    extension(MqttServer server)
    {
        /// <summary>Sends the limits of the broker to every client that connects.</summary>
        /// <param name="capabilities">The limits.</param>
        /// <returns>A resource that stops sending the limits when it is disposed.</returns>
        /// <remarks>
        /// Use <see cref="MqttServerLifetimeOptions.ConfigureBeforeStart"/> to reach the first client as well. MQTT 3.1.1
        /// clients do not receive the limits, because their protocol cannot carry them.
        /// </remarks>
        public IDisposable AdvertiseCapabilities(MqttAdvertisedCapabilities capabilities)
        {
            ArgumentNullException.ThrowIfNull(server);
            ArgumentNullException.ThrowIfNull(capabilities);
            return server.ConnAckPackets().Subscribe(eventArgs => capabilities.ApplyTo((MqttConnAckPacket)eventArgs.Packet));
        }

        /// <summary>Observes the connection acknowledgements before the broker sends them.</summary>
        /// <returns>An event sequence in which every packet is a <see cref="MqttConnAckPacket"/>.</returns>
        /// <remarks>A synchronous observer can change the packet.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<InterceptingPacketEventArgs> ConnAckPackets() =>
            server.InterceptingOutboundPacket().Where(static eventArgs => eventArgs.Packet is MqttConnAckPacket);

        /// <summary>Observes the connection acknowledgements before the broker sends them asynchronously.</summary>
        /// <returns>An asynchronous event sequence in which every packet is a <see cref="MqttConnAckPacket"/>.</returns>
        /// <remarks>The broker waits for the observer, so the observer can change the packet.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<InterceptingPacketEventArgs> ObserveConnAckPackets() =>
            server.ObserveInterceptingOutboundPacket().Where(static eventArgs => eventArgs.Packet is MqttConnAckPacket);
    }
}
