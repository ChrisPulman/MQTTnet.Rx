// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Configures transport details that MQTTnet offers only as option properties.</summary>
public static class MqttServerTransportOptionsExtensions
{
    /// <summary>Provides transport configuration.</summary>
    /// <param name="builder">The server-options builder.</param>
    extension(MqttServerOptionsBuilder builder)
    {
        /// <summary>Sets how often the broker looks for clients that exceeded their keep-alive period.</summary>
        /// <param name="interval">The time between two checks.</param>
        /// <returns>The original builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        public MqttServerOptionsBuilder WithKeepAliveMonitorInterval(TimeSpan interval)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
            return builder.ConfigureOptions(options => options.KeepAliveOptions.MonitorInterval = interval);
        }

        /// <summary>Sets the size of the buffer in which every connection builds its packets.</summary>
        /// <param name="initialSize">The initial size in bytes.</param>
        /// <param name="maximumSize">The largest size in bytes that is kept for later packets.</param>
        /// <returns>The original builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="initialSize"/> is not positive or is greater than <paramref name="maximumSize"/>.
        /// </exception>
        public MqttServerOptionsBuilder WithWriterBuffer(int initialSize, int maximumSize)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialSize);
            ArgumentOutOfRangeException.ThrowIfLessThan(maximumSize, initialSize);
            return builder.ConfigureOptions(options =>
            {
                options.WriterBufferSize = initialSize;
                options.WriterBufferSizeMax = maximumSize;
            });
        }

        /// <summary>Sets whether both endpoints send small packets at once instead of combining them.</summary>
        /// <param name="isEnabled">Whether to send small packets at once.</param>
        /// <returns>The original builder.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttServerOptionsBuilder WithNoDelay(bool isEnabled) =>
            builder.ConfigureOptions(options =>
            {
                options.DefaultEndpointOptions.NoDelay = isEnabled;
                options.TlsEndpointOptions.NoDelay = isEnabled;
            });

        /// <summary>Sets how both endpoints close a socket that still has data to send.</summary>
        /// <param name="linger">The linger behavior.</param>
        /// <returns>The original builder.</returns>
        public MqttServerOptionsBuilder WithLinger(LingerOption linger)
        {
            ArgumentNullException.ThrowIfNull(linger);
            return builder.ConfigureOptions(options =>
            {
                options.DefaultEndpointOptions.LingerState = linger;
                options.TlsEndpointOptions.LingerState = linger;
            });
        }

        /// <summary>Limits the cipher suites of the encrypted endpoint.</summary>
        /// <param name="cipherSuites">The allowed cipher suites.</param>
        /// <returns>The original builder.</returns>
        /// <exception cref="ArgumentException"><paramref name="cipherSuites"/> is empty.</exception>
        /// <exception cref="PlatformNotSupportedException">The operating system does not let an application choose the cipher suites.</exception>
        [UnsupportedOSPlatform("windows")]
        [UnsupportedOSPlatform("android")]
        public MqttServerOptionsBuilder WithCipherSuites(params TlsCipherSuite[] cipherSuites)
        {
            ArgumentNullException.ThrowIfNull(cipherSuites);
            if (cipherSuites.Length == 0)
            {
                throw new ArgumentException("At least one cipher suite is required.", nameof(cipherSuites));
            }

            return builder.ConfigureOptions(options => options.TlsEndpointOptions.CipherSuitesPolicy = new(cipherSuites));
        }
    }
}
