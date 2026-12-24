// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Decodes inspected MQTT traffic into typed packets.</summary>
/// <remarks>
/// Subscribe before the client connects. MQTTnet closes the connection when the first inspection starts while the client
/// already waits for a packet.
/// </remarks>
public static class MqttPacketTraceExtensions
{
    /// <summary>Provides packet tracing for MQTT clients.</summary>
    /// <param name="client">The MQTT client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Observes all sent and received packets as typed packets.</summary>
        /// <returns>The packet traces in the order in which the client reports them.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttPacketTrace> TracePackets() => client.TracePackets(MqttPacketTraceOptions.Default);

        /// <summary>Observes all sent and received packets as typed packets.</summary>
        /// <param name="options">The decoding options.</param>
        /// <returns>The packet traces in the order in which the client reports them.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttPacketTrace> TracePackets(MqttPacketTraceOptions options) =>
            client.InspectPacket().DecodePackets(options);

        /// <summary>Observes all sent and received packets as typed packets asynchronously.</summary>
        /// <returns>The packet traces in the order in which the client reports them.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttPacketTrace> ObserveTracePackets() =>
            client.ObserveTracePackets(MqttPacketTraceOptions.Default);

        /// <summary>Observes all sent and received packets as typed packets asynchronously.</summary>
        /// <param name="options">The decoding options.</param>
        /// <returns>The packet traces in the order in which the client reports them.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttPacketTrace> ObserveTracePackets(MqttPacketTraceOptions options) =>
            client.TracePackets(options).ToSignal();
    }

    /// <summary>Provides decoding for inspected packet sequences.</summary>
    /// <param name="source">The inspected packets of one client.</param>
    extension(IObservable<InspectMqttPacketEventArgs> source)
    {
        /// <summary>Decodes packets as MQTT 5 until a CONNECT packet announces another version.</summary>
        /// <returns>The packet traces. Decoding failures are part of the traces.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttPacketTrace> DecodePackets() => source.DecodePackets(MqttPacketTraceOptions.Default);

        /// <summary>Decodes packets with a protocol version until a CONNECT packet announces another version.</summary>
        /// <param name="protocolVersion">The protocol version of a connection that already exists.</param>
        /// <returns>The packet traces. Decoding failures are part of the traces.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttPacketTrace> DecodePackets(MqttProtocolVersion protocolVersion) =>
            source.DecodePackets(new MqttPacketTraceOptions { ProtocolVersion = protocolVersion });

        /// <summary>Decodes packets.</summary>
        /// <param name="options">The decoding options.</param>
        /// <returns>The packet traces. Decoding failures are part of the traces.</returns>
        public IObservable<MqttPacketTrace> DecodePackets(MqttPacketTraceOptions options)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(options);

            // MQTTnet inspects sent and received packets on different threads.
            return Signal.Defer(
                () => source.Synchronize().Select(new MqttPacketDecoder(options).Decode));
        }
    }

    /// <summary>Provides filters for packet traces.</summary>
    /// <param name="source">The packet traces.</param>
    extension(IObservable<MqttPacketTrace> source)
    {
        /// <summary>Keeps the packets of the given types.</summary>
        /// <param name="packetTypes">The control packet types to keep.</param>
        /// <returns>The matching packet traces.</returns>
        public IObservable<MqttPacketTrace> WherePacketType(params MqttControlPacketType[] packetTypes)
        {
            ArgumentNullException.ThrowIfNull(packetTypes);
            return source.Where(trace => Array.IndexOf(packetTypes, trace.PacketType) >= 0);
        }
    }

    /// <summary>Provides decoding for asynchronous inspected packet sequences.</summary>
    /// <param name="source">The inspected packets of one client.</param>
    extension(IObservableAsync<InspectMqttPacketEventArgs> source)
    {
        /// <summary>Decodes packets as MQTT 5 until a CONNECT packet announces another version.</summary>
        /// <returns>The packet traces. Decoding failures are part of the traces.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttPacketTrace> DecodePackets() =>
            source.DecodePackets(MqttPacketTraceOptions.Default);

        /// <summary>Decodes packets with a protocol version until a CONNECT packet announces another version.</summary>
        /// <param name="protocolVersion">The protocol version of a connection that already exists.</param>
        /// <returns>The packet traces. Decoding failures are part of the traces.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttPacketTrace> DecodePackets(MqttProtocolVersion protocolVersion) =>
            source.DecodePackets(new MqttPacketTraceOptions { ProtocolVersion = protocolVersion });

        /// <summary>Decodes packets.</summary>
        /// <param name="options">The decoding options.</param>
        /// <returns>The packet traces. Decoding failures are part of the traces.</returns>
        public IObservableAsync<MqttPacketTrace> DecodePackets(MqttPacketTraceOptions options)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(options);
            return SignalAsync.Create<MqttPacketTrace>((observer, cancellationToken) =>
            {
                var decoder = new MqttPacketDecoder(options);
                return source.SubscribeAsync(
                    new SerializingObserverAsync<InspectMqttPacketEventArgs, MqttPacketTrace>(
                        observer,
                        (args, _) => new(decoder.Decode(args))),
                    cancellationToken);
            });
        }
    }

    /// <summary>Provides filters for asynchronous packet traces.</summary>
    /// <param name="source">The packet traces.</param>
    extension(IObservableAsync<MqttPacketTrace> source)
    {
        /// <summary>Keeps the packets of the given types.</summary>
        /// <param name="packetTypes">The control packet types to keep.</param>
        /// <returns>The matching packet traces.</returns>
        public IObservableAsync<MqttPacketTrace> WherePacketType(params MqttControlPacketType[] packetTypes)
        {
            ArgumentNullException.ThrowIfNull(packetTypes);
            return source.Where(trace => Array.IndexOf(packetTypes, trace.PacketType) >= 0);
        }
    }

    /// <summary>Provides decoding for one inspected packet.</summary>
    /// <param name="args">The inspected packet.</param>
    extension(InspectMqttPacketEventArgs args)
    {
        /// <summary>Decodes the packet as MQTT 5, or as the version that a CONNECT packet announces.</summary>
        /// <returns>The packet trace. A decoding failure is part of the trace.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttPacketTrace ToPacketTrace() => args.ToPacketTrace(MqttPacketTraceOptions.Default);

        /// <summary>Decodes the packet.</summary>
        /// <param name="options">The decoding options.</param>
        /// <returns>The packet trace. A decoding failure is part of the trace.</returns>
        public MqttPacketTrace ToPacketTrace(MqttPacketTraceOptions options)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(options);
            return new MqttPacketDecoder(options).Decode(args);
        }
    }
}
