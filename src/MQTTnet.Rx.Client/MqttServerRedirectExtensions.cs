// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using MQTTnet.Rx.Client.ResilientClient.Internal;
using ReactiveUI.Primitives.Signals;
#endif
using MQTTnet.Exceptions;
using ReactiveUI.Primitives.Async;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides the MQTT 5 server redirects of refused and closed connections.</summary>
public static class MqttServerRedirectExtensions
{
    /// <summary>Provides the redirects of an MQTT client.</summary>
    /// <param name="client">The MQTT client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Observes the redirects of refused and closed connections.</summary>
        /// <returns>The redirects. Each one is emitted after the connection ended.</returns>
        /// <remarks>The client copies every packet while a subscription exists.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerRedirect> ServerRedirects() =>
            Signal.Create<MqttServerRedirect>(observer => new ServerRedirectSubscription(client, observer));

        /// <summary>Observes the redirects of refused and closed connections through an asynchronous observable.</summary>
        /// <returns>The redirects. Each one is emitted after the connection ended.</returns>
        /// <remarks>The client copies every packet while a subscription exists.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerRedirect> ObserveServerRedirects() => client.ServerRedirects().ToSignal();
    }

    /// <summary>Provides the redirects of a resilient MQTT client.</summary>
    /// <param name="client">The resilient MQTT client.</param>
    extension(IResilientMqttClient client)
    {
        /// <summary>Observes the redirects of refused and closed connections.</summary>
        /// <returns>The redirects. Each one is emitted after the connection ended.</returns>
        /// <remarks>The client follows a redirect only when its options contain a redirect handler.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerRedirect> ServerRedirects() => client.InternalClient.ServerRedirects();

        /// <summary>Observes the redirects of refused and closed connections through an asynchronous observable.</summary>
        /// <returns>The redirects. Each one is emitted after the connection ended.</returns>
        /// <remarks>The client follows a redirect only when its options contain a redirect handler.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerRedirect> ObserveServerRedirects() => client.InternalClient.ObserveServerRedirects();
    }

    /// <summary>Provides the redirect of a connection attempt.</summary>
    /// <param name="connectResult">The answer of the server.</param>
    extension(MqttClientConnectResult connectResult)
    {
        /// <summary>Gets the redirect of a refused connection.</summary>
        /// <param name="redirect">Receives the redirect.</param>
        /// <returns><see langword="true"/> when the server asked for another server.</returns>
        public bool TryGetServerRedirect([NotNullWhen(true)] out MqttServerRedirect? redirect)
        {
            ArgumentNullException.ThrowIfNull(connectResult);
            return ServerRedirectReader.TryRead((int)connectResult.ResultCode, connectResult.ServerReference, out redirect);
        }
    }

    /// <summary>Provides the redirect of a disconnection.</summary>
    /// <param name="args">The disconnection details.</param>
    extension(MqttClientDisconnectedEventArgs args)
    {
        /// <summary>Gets the redirect of a refused connection or of a failed request.</summary>
        /// <param name="redirect">Receives the redirect.</param>
        /// <returns><see langword="true"/> when the server asked for another server.</returns>
        /// <remarks>The details of a connection that the server closed do not contain the redirect. Observe the server
        /// redirects of the client for this case.</remarks>
        public bool TryGetServerRedirect([NotNullWhen(true)] out MqttServerRedirect? redirect)
        {
            ArgumentNullException.ThrowIfNull(args);
            redirect = null;
            return args.Exception is MqttClientUnexpectedDisconnectReceivedException exception
                ? exception.TryGetServerRedirect(out redirect)
                : args.ConnectResult is not null && args.ConnectResult.TryGetServerRedirect(out redirect);
        }
    }

    /// <summary>Provides the redirect of a request that failed because the server closed the connection.</summary>
    /// <param name="exception">The failure of the request.</param>
    extension(MqttClientUnexpectedDisconnectReceivedException exception)
    {
        /// <summary>Gets the redirect of the closed connection.</summary>
        /// <param name="redirect">Receives the redirect.</param>
        /// <returns><see langword="true"/> when the server asked for another server.</returns>
        public bool TryGetServerRedirect([NotNullWhen(true)] out MqttServerRedirect? redirect)
        {
            ArgumentNullException.ThrowIfNull(exception);
            return ServerRedirectReader.TryRead((int)exception.ReasonCode.GetValueOrDefault(), exception.ServerReference, out redirect);
        }
    }
}
