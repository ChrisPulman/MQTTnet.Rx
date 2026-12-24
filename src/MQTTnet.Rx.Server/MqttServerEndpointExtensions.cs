// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Configures server endpoints for the network stacks that the host supports.</summary>
public static class MqttServerEndpointExtensions
{
    /// <summary>Provides endpoint adaptation for built server options.</summary>
    /// <param name="options">The server options to adapt.</param>
    extension(MqttServerOptions options)
    {
        /// <summary>Turns off the default IPv6 listeners when this machine cannot open them.</summary>
        /// <param name="isIPv6Supported">Whether this machine can open IPv6 listeners.</param>
        /// <returns>The original options.</returns>
        /// <remarks>An explicitly chosen IPv6 address is kept, so an impossible binding still fails to start.</remarks>
        internal MqttServerOptions AdaptToHost(bool isIPv6Supported)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (isIPv6Supported)
            {
                return options;
            }

            DisableDefaultIPv6Listener(options.DefaultEndpointOptions);
            DisableDefaultIPv6Listener(options.TlsEndpointOptions);
            return options;
        }
    }

    /// <summary>Provides loopback endpoint configuration.</summary>
    /// <param name="builder">The server-options builder.</param>
    extension(MqttServerOptionsBuilder builder)
    {
        /// <summary>Enables an unencrypted endpoint that accepts connections from this machine only.</summary>
        /// <param name="port">The TCP port to listen on.</param>
        /// <returns>The original builder.</returns>
        /// <remarks>The endpoint listens on IPv4, and on IPv6 when this machine can bind the IPv6 loopback address.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttServerOptionsBuilder WithLoopbackEndpoint(int port) =>
            builder.WithLoopbackEndpoint(port, ListenerProbe.CanBind(IPAddress.IPv6Loopback));

        /// <summary>Enables an unencrypted loopback endpoint for a known level of IPv6 support.</summary>
        /// <param name="port">The TCP port to listen on.</param>
        /// <param name="isIPv6Supported">Whether this machine can open IPv6 listeners.</param>
        /// <returns>The original builder.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal MqttServerOptionsBuilder WithLoopbackEndpoint(int port, bool isIPv6Supported) => builder
            .WithDefaultEndpoint()
            .WithDefaultEndpointBoundIPAddress(IPAddress.Loopback)
            .WithDefaultEndpointBoundIPV6Address(isIPv6Supported ? IPAddress.IPv6Loopback : IPAddress.None)
            .WithDefaultEndpointPort(port);
    }

    /// <summary>Turns off an IPv6 listener that still has its default wildcard address.</summary>
    /// <param name="endpoint">The endpoint to adapt.</param>
    private static void DisableDefaultIPv6Listener(MqttServerTcpEndpointBaseOptions endpoint)
    {
        if (!endpoint.BoundInterNetworkV6Address.Equals(IPAddress.IPv6Any))
        {
            return;
        }

        endpoint.BoundInterNetworkV6Address = IPAddress.None;
    }
}
