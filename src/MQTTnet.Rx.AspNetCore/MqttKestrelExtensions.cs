// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.AspNetCore.Reactive;
#else
namespace MQTTnet.Rx.AspNetCore;
#endif

/// <summary>Opens MQTT listeners in Kestrel without HTTP.</summary>
/// <remarks>The application needs <c>WithMqttConnectionHandler</c> or <c>WithMqttServer</c> in its services.</remarks>
public static class MqttKestrelExtensions
{
    /// <summary>Provides MQTT listeners.</summary>
    /// <param name="options">The Kestrel options.</param>
    extension(KestrelServerOptions options)
    {
        /// <summary>Listens for unencrypted MQTT connections on every network address.</summary>
        /// <param name="port">The TCP port.</param>
        /// <returns>The same Kestrel options.</returns>
        public KestrelServerOptions ListenMqtt(int port)
        {
            options.ListenAnyIP(port, UseMqttOnly);
            return options;
        }

        /// <summary>Listens for unencrypted MQTT connections on one network address.</summary>
        /// <param name="endPoint">The address and the TCP port.</param>
        /// <returns>The same Kestrel options.</returns>
        public KestrelServerOptions ListenMqtt(IPEndPoint endPoint)
        {
            options.Listen(endPoint, UseMqttOnly);
            return options;
        }

        /// <summary>Listens for MQTT connections over TLS on every network address.</summary>
        /// <param name="port">The TCP port.</param>
        /// <param name="configure">Configures the certificate and, for mutual TLS, the client-certificate mode.</param>
        /// <returns>The same Kestrel options.</returns>
        public KestrelServerOptions ListenMqttTls(int port, Action<HttpsConnectionAdapterOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            options.ListenAnyIP(port, listener => UseMqttWithTls(listener, configure));
            return options;
        }

        /// <summary>Listens for MQTT connections over TLS on one network address.</summary>
        /// <param name="endPoint">The address and the TCP port.</param>
        /// <param name="configure">Configures the certificate and, for mutual TLS, the client-certificate mode.</param>
        /// <returns>The same Kestrel options.</returns>
        public KestrelServerOptions ListenMqttTls(IPEndPoint endPoint, Action<HttpsConnectionAdapterOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            options.Listen(endPoint, listener => UseMqttWithTls(listener, configure));
            return options;
        }
    }

    /// <summary>Serves MQTT on a listener.</summary>
    /// <param name="listener">The listener.</param>
    private static void UseMqttOnly(ListenOptions listener)
    {
        // Without an HTTP version, TLS does not offer HTTP protocols to the MQTT client.
        listener.Protocols = HttpProtocols.None;
        _ = listener.UseMqtt();
    }

    /// <summary>Serves MQTT over TLS on a listener.</summary>
    /// <param name="listener">The listener.</param>
    /// <param name="configure">Configures TLS.</param>
    private static void UseMqttWithTls(ListenOptions listener, Action<HttpsConnectionAdapterOptions> configure)
    {
        _ = listener.UseHttps(configure);
        UseMqttOnly(listener);
    }
}
