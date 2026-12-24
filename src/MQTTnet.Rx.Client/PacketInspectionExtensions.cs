// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using ReactiveUI.Primitives.Async;
using ReactiveUI.Primitives.Disposables;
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

/// <summary>Inspects the packets of clients from their first connection on.</summary>
public static class PacketInspectionExtensions
{
    /// <summary>Inspects the packets of MQTT clients.</summary>
    /// <param name="clients">The clients, which should not be connected yet.</param>
    extension(IObservable<IMqttClient> clients)
    {
        /// <summary>Sends every packet of the clients to an observer.</summary>
        /// <param name="observer">Receives the sent and received packets.</param>
        /// <returns>The same clients. The inspection ends with the subscription.</returns>
        /// <remarks>Use it before <c>WithClientOptions</c>. A client that is already connected is inspected from its
        /// next connection on.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IMqttClient> WithPacketInspection(IObserver<InspectMqttPacketEventArgs> observer) =>
            Inspect(clients, static client => client, observer);

        /// <summary>Sends every packet of the clients to a callback.</summary>
        /// <param name="onPacket">Receives the sent and received packets.</param>
        /// <returns>The same clients. The inspection ends with the subscription.</returns>
        /// <remarks>Use it before <c>WithClientOptions</c>. A client that is already connected is inspected from its
        /// next connection on.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IMqttClient> WithPacketInspection(Action<InspectMqttPacketEventArgs> onPacket) =>
            Inspect(clients, static client => client, onPacket);
    }

    /// <summary>Inspects the packets of resilient MQTT clients.</summary>
    /// <param name="clients">The clients, which should not be started yet.</param>
    extension(IObservable<IResilientMqttClient> clients)
    {
        /// <summary>Sends every packet of the clients to an observer.</summary>
        /// <param name="observer">Receives the sent and received packets.</param>
        /// <returns>The same clients. The inspection ends with the subscription.</returns>
        /// <remarks>Use it before <c>WithResilientClientOptions</c>. A client that is already connected is inspected
        /// from its next connection on.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IResilientMqttClient> WithPacketInspection(
            IObserver<InspectMqttPacketEventArgs> observer) =>
            Inspect(clients, static client => client.InternalClient, observer);

        /// <summary>Sends every packet of the clients to a callback.</summary>
        /// <param name="onPacket">Receives the sent and received packets.</param>
        /// <returns>The same clients. The inspection ends with the subscription.</returns>
        /// <remarks>Use it before <c>WithResilientClientOptions</c>. A client that is already connected is inspected
        /// from its next connection on.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IResilientMqttClient> WithPacketInspection(Action<InspectMqttPacketEventArgs> onPacket) =>
            Inspect(clients, static client => client.InternalClient, onPacket);
    }

    /// <summary>Inspects the packets of MQTT clients in an asynchronous sequence.</summary>
    /// <param name="clients">The clients, which should not be connected yet.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Sends every packet of the clients to an observer.</summary>
        /// <param name="observer">Receives the sent and received packets.</param>
        /// <returns>The same clients. The inspection ends with the subscription.</returns>
        /// <remarks>Use it before <c>WithClientOptions</c>. A client that is already connected is inspected from its
        /// next connection on.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IMqttClient> WithPacketInspection(IObserver<InspectMqttPacketEventArgs> observer) =>
            clients.ToObservable().WithPacketInspection(observer).ToSignal();

        /// <summary>Sends every packet of the clients to a callback.</summary>
        /// <param name="onPacket">Receives the sent and received packets.</param>
        /// <returns>The same clients. The inspection ends with the subscription.</returns>
        /// <remarks>Use it before <c>WithClientOptions</c>. A client that is already connected is inspected from its
        /// next connection on.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IMqttClient> WithPacketInspection(Action<InspectMqttPacketEventArgs> onPacket) =>
            clients.ToObservable().WithPacketInspection(onPacket).ToSignal();
    }

    /// <summary>Inspects the packets of resilient MQTT clients in an asynchronous sequence.</summary>
    /// <param name="clients">The clients, which should not be started yet.</param>
    extension(IObservableAsync<IResilientMqttClient> clients)
    {
        /// <summary>Sends every packet of the clients to an observer.</summary>
        /// <param name="observer">Receives the sent and received packets.</param>
        /// <returns>The same clients. The inspection ends with the subscription.</returns>
        /// <remarks>Use it before <c>WithResilientClientOptions</c>. A client that is already connected is inspected
        /// from its next connection on.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IResilientMqttClient> WithPacketInspection(
            IObserver<InspectMqttPacketEventArgs> observer) =>
            clients.ToObservable().WithPacketInspection(observer).ToSignal();

        /// <summary>Sends every packet of the clients to a callback.</summary>
        /// <param name="onPacket">Receives the sent and received packets.</param>
        /// <returns>The same clients. The inspection ends with the subscription.</returns>
        /// <remarks>Use it before <c>WithResilientClientOptions</c>. A client that is already connected is inspected
        /// from its next connection on.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IResilientMqttClient> WithPacketInspection(
            Action<InspectMqttPacketEventArgs> onPacket) =>
            clients.ToObservable().WithPacketInspection(onPacket).ToSignal();
    }

    /// <summary>Sends every packet of the clients to an observer.</summary>
    /// <typeparam name="TClient">The client type.</typeparam>
    /// <param name="clients">The clients.</param>
    /// <param name="getClient">Gets the client that sends the packets.</param>
    /// <param name="observer">Receives the packets.</param>
    /// <returns>The same clients.</returns>
    private static IObservable<TClient> Inspect<TClient>(
        IObservable<TClient> clients,
        Func<TClient, IMqttClient> getClient,
        IObserver<InspectMqttPacketEventArgs> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        return Inspect(clients, getClient, observer.OnNext);
    }

    /// <summary>Sends every packet of the clients to a callback.</summary>
    /// <typeparam name="TClient">The client type.</typeparam>
    /// <param name="clients">The clients.</param>
    /// <param name="getClient">Gets the client that sends the packets.</param>
    /// <param name="onPacket">Receives the packets.</param>
    /// <returns>The same clients.</returns>
    private static IObservable<TClient> Inspect<TClient>(
        IObservable<TClient> clients,
        Func<TClient, IMqttClient> getClient,
        Action<InspectMqttPacketEventArgs> onPacket)
    {
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(onPacket);

        return Signal.Create<TClient>(observer =>
        {
            var inspected = new HashSet<IMqttClient>(ReferenceEqualityComparer.Instance);
            var subscriptions = new MultipleDisposable();
            subscriptions.Add(clients.Subscribe(
                client =>
                {
                    var inner = getClient(client);
                    if (inspected.Add(inner))
                    {
                        subscriptions.Add(inner.InspectPacket().Subscribe(onPacket));
                    }

                    observer.OnNext(client);
                },
                observer.OnError,
                observer.OnCompleted));
            return subscriptions;
        });
    }
}
