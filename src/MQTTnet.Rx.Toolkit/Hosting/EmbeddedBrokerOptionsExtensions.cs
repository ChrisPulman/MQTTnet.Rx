// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Security;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Translates and describes the options of the embedded broker.</summary>
internal static class EmbeddedBrokerOptionsExtensions
{
    /// <summary>Provides the translation to MQTTnet and the texts for the user.</summary>
    /// <param name="options">The options.</param>
    extension(EmbeddedBrokerOptions options)
    {
        /// <summary>Gets a value indicating whether the broker accepts unencrypted connections.</summary>
        internal bool HasPlainEndpoint => options.Settings.Tls is not { IsRequired: true };

        /// <summary>Creates the server options.</summary>
        /// <param name="builder">The builder of the server factory.</param>
        /// <param name="certificates">Receives the server certificate, which must stay valid while the broker runs.</param>
        /// <param name="isIPv6Supported">Whether the host supports IPv6.</param>
        /// <returns>The server options.</returns>
        /// <exception cref="InvalidOperationException">The server certificate cannot be used.</exception>
        internal MqttServerOptions Build(MqttServerOptionsBuilder builder, CertificateSet certificates, bool isIPv6Supported)
        {
            var settings = options.Settings;
            var address = options.Scope == BrokerBindScope.Loopback ? IPAddress.Loopback : IPAddress.Any;
            var addressV6 = EmbeddedBrokerHost.GetIPv6Address(options.Scope, isIPv6Supported);
            _ = builder
                .WithPersistentSessions(settings.PersistentSessions)
                .WithMaxPendingMessagesPerClient(settings.MaxPendingMessages)
                .WithPendingMessagesOverflowStrategy(settings.OverflowStrategy);
            _ = options.HasPlainEndpoint
                ? builder
                    .WithDefaultEndpoint()
                    .WithDefaultEndpointPort(options.Port)
                    .WithDefaultEndpointBoundIPAddress(address)
                    .WithDefaultEndpointBoundIPV6Address(addressV6)
                : builder.WithoutDefaultEndpoint();
            if (settings.Tls is { } tls)
            {
                var certificate = LoadCertificate(tls, certificates);
                _ = builder
                    .WithEncryptedEndpoint()
                    .WithEncryptedEndpointPort(tls.Port)
                    .WithEncryptedEndpointBoundIPAddress(address)
                    .WithEncryptedEndpointBoundIPV6Address(addressV6)
                    .WithEncryptionCertificate(new MqttServerCertificateProvider(certificate));
            }

            options.Configure?.Invoke(builder);
            return builder.Build();
        }

        /// <summary>Describes where the broker listens.</summary>
        /// <returns>The endpoints and the bind scope in one line.</returns>
        internal string Describe()
        {
            var endpoints = (options.HasPlainEndpoint, options.Settings.Tls) switch
            {
                (true, { } tls) => $"port {options.Port} and TLS port {tls.Port}",
                (false, { } tls) => $"TLS port {tls.Port}",
                _ => $"port {options.Port}",
            };
            return $"{endpoints} ({(options.Scope == BrokerBindScope.Loopback ? "this computer only" : "all network interfaces")})";
        }

        /// <summary>Explains the risk of an endpoint that other computers can reach.</summary>
        /// <returns>The warning, or null when only this computer can connect.</returns>
        internal string? GetExposureWarning() => (options.Scope, options.Settings.Credentials) switch
        {
            (BrokerBindScope.Loopback, _) => null,
            (_, null) => "Every device on the connected networks can connect, read and publish without a password.",
            _ when options.HasPlainEndpoint => "Every device on the connected networks can reach this broker. The password is sent unencrypted unless clients use TLS.",
            _ => "Every device on the connected networks can reach this broker.",
        };

        /// <summary>Determines whether the broker listens on a port.</summary>
        /// <param name="port">The TCP port.</param>
        /// <returns><see langword="true"/> for the unencrypted and the encrypted endpoint.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool Uses(int port) => (options.HasPlainEndpoint && port == options.Port) || port == options.Settings.Tls?.Port;
    }

    /// <summary>Loads the server certificate and explains a failure, because the messages of the cryptographic library omit the cause.</summary>
    /// <param name="tls">The encrypted endpoint.</param>
    /// <param name="certificates">Receives the certificate.</param>
    /// <returns>The certificate with its private key.</returns>
    /// <exception cref="InvalidOperationException">The certificate file is missing, cannot be read or contains no private key.</exception>
    private static X509Certificate2 LoadCertificate(BrokerTls tls, CertificateSet certificates)
    {
        if (tls.CertificatePath.Length == 0)
        {
            throw new InvalidOperationException("The encrypted endpoint needs a certificate file.");
        }

        try
        {
            var certificate = certificates.LoadPkcs12(tls.CertificatePath, tls.CertificatePassword)[0];
            return certificate.HasPrivateKey
                ? certificate
                : throw new InvalidOperationException($"The certificate file has no private key: {tls.CertificatePath}");
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException($"The certificate file cannot be opened: {exception.GetBaseException().Message}", exception);
        }
    }
}
