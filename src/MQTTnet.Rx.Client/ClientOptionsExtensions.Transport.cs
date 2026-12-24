// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides TLS, WebSocket, credential and cloud helpers for client options.</summary>
public static partial class ClientOptionsExtensions
{
    /// <summary>The HTTPS port, which AWS IoT Core also accepts for MQTT.</summary>
    private const int HttpsPort = 443;

    /// <summary>The protocol name that selects MQTT with a client certificate on port 443 of AWS IoT Core.</summary>
    private const string AwsMqttProtocol = "x-amzn-mqtt-ca";

    /// <summary>Provides TLS, WebSocket, credential and cloud helpers for a client options builder.</summary>
    /// <param name="builder">The builder to configure.</param>
    extension(MqttClientOptionsBuilder builder)
    {
        /// <summary>Enables TLS and changes its settings.</summary>
        /// <param name="configure">Changes the settings that the TLS helpers made before.</param>
        /// <returns>The builder for chaining.</returns>
        /// <remarks>All TLS helpers of this class work on one set of settings. MQTTnet's own <c>WithTlsOptions</c>
        /// replaces them until the next helper is called.</remarks>
        public MqttClientOptionsBuilder WithTls(Action<MqttClientTlsOptionsBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(configure);

            return ClientTlsOptions.Configure(builder, configure);
        }

        /// <summary>Enables TLS and sets the server name that the certificate must match.</summary>
        /// <param name="targetHost">The server name.</param>
        /// <returns>The builder for chaining.</returns>
        public MqttClientOptionsBuilder WithTlsTargetHost(string targetHost)
        {
            ArgumentNullException.ThrowIfNull(targetHost);
            return builder.WithTls(options => options.WithTargetHost(targetHost));
        }

        /// <summary>Enables TLS and trusts only certificates that lead to one of the specified authorities.</summary>
        /// <param name="certificates">The certificates of the trusted authorities.</param>
        /// <returns>The builder for chaining.</returns>
        public MqttClientOptionsBuilder WithTlsTrustChain(X509Certificate2Collection certificates)
        {
            ArgumentNullException.ThrowIfNull(certificates);
            return builder.WithTls(options => options.WithTrustChain(certificates));
        }

        /// <summary>Enables TLS and sets how revoked certificates are detected.</summary>
        /// <param name="revocationMode">The revocation mode.</param>
        /// <returns>The builder for chaining.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttClientOptionsBuilder WithTlsRevocationMode(X509RevocationMode revocationMode) =>
            builder.WithTls(options => options.WithRevocationMode(revocationMode));

        /// <summary>Enables TLS and sets the application protocols (ALPN) offered to the server.</summary>
        /// <param name="protocols">The protocols in the order of preference.</param>
        /// <returns>The builder for chaining.</returns>
        public MqttClientOptionsBuilder WithTlsApplicationProtocols(params SslApplicationProtocol[] protocols)
        {
            ArgumentNullException.ThrowIfNull(protocols);
            return builder.WithTls(options => options.WithApplicationProtocols([.. protocols]));
        }

        /// <summary>Enables TLS and selects the client certificate during the handshake.</summary>
        /// <param name="certificateSelectionHandler">Selects one of the client certificates.</param>
        /// <returns>The builder for chaining.</returns>
        public MqttClientOptionsBuilder WithTlsCertificateSelection(
            Func<MqttClientCertificateSelectionEventArgs, X509Certificate> certificateSelectionHandler)
        {
            ArgumentNullException.ThrowIfNull(certificateSelectionHandler);
            return builder.WithTls(options => options.WithCertificateSelectionHandler(certificateSelectionHandler));
        }

        /// <summary>Enables TLS and gets the client certificates for each connection, so that they can be renewed.</summary>
        /// <param name="certificatesProvider">Gets the client certificates.</param>
        /// <returns>The builder for chaining.</returns>
        public MqttClientOptionsBuilder WithTlsClientCertificatesProvider(
            Func<X509CertificateCollection> certificatesProvider)
        {
            ArgumentNullException.ThrowIfNull(certificatesProvider);
            return builder.WithTls(options =>
                options.WithClientCertificatesProvider(new DelegateMqttClientCertificatesProvider(certificatesProvider)));
        }

        /// <summary>Uses the WebSocket transport and changes its settings.</summary>
        /// <param name="uri">The WebSocket address.</param>
        /// <param name="configure">Changes headers, sub-protocols, proxy, cookies and other settings.</param>
        /// <returns>The builder for chaining.</returns>
        public MqttClientOptionsBuilder WithWebSocketUri(string uri, Action<MqttClientWebSocketOptionsBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(uri);
            ArgumentNullException.ThrowIfNull(configure);

            return builder.WithWebSocketServer(options => configure(options.WithUri(uri)));
        }

        /// <summary>Gets the credentials for each connection attempt, so that tokens can be renewed.</summary>
        /// <param name="provider">Gets the user name and the password.</param>
        /// <returns>The builder for chaining.</returns>
        /// <remarks>The callback also runs for each reconnect. It must return quickly.</remarks>
        public MqttClientOptionsBuilder WithUserCredentials(
            Func<MqttClientOptions, (string UserName, byte[]? Password)> provider)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(provider);

            return builder.WithCredentials(new DelegateMqttClientCredentialsProvider(provider));
        }

        /// <summary>Configures the connection to an Azure IoT Hub with a token that is renewed for each connection.</summary>
        /// <param name="iotHubHostname">The host name of the IoT Hub.</param>
        /// <param name="deviceId">The device ID.</param>
        /// <param name="sasTokenFactory">Creates the shared access signature for each connection attempt.</param>
        /// <returns>The builder for chaining.</returns>
        public MqttClientOptionsBuilder ForAzureIotHub(
            string iotHubHostname,
            string deviceId,
            Func<string> sasTokenFactory)
        {
            ArgumentNullException.ThrowIfNull(sasTokenFactory);

            var userName = GetIotHubUserName(iotHubHostname, deviceId);
            return builder
                .ForAzureIotHub(iotHubHostname, deviceId, string.Empty)
                .WithUserCredentials(_ => (userName, Encoding.UTF8.GetBytes(sasTokenFactory())));
        }

        /// <summary>Configures the connection to AWS IoT Core with a client certificate.</summary>
        /// <param name="endpoint">The host name of the AWS IoT data endpoint.</param>
        /// <param name="clientId">The client ID, which the AWS IoT policy must allow.</param>
        /// <param name="certificate">The client certificate with its private key.</param>
        /// <param name="useAlpn443">Whether to use port 443 for networks that block port 8883.</param>
        /// <returns>The builder for chaining.</returns>
        public MqttClientOptionsBuilder ForAwsIotCore(
            string endpoint,
            string clientId,
            X509Certificate2 certificate,
            bool useAlpn443)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(endpoint);
            ArgumentNullException.ThrowIfNull(clientId);
            ArgumentNullException.ThrowIfNull(certificate);

            _ = builder.WithTcpServer(endpoint, useAlpn443 ? HttpsPort : SecureMqttPort)
                .WithClientId(clientId)
                .WithTlsClientCertificate(certificate);
            return useAlpn443 ? builder.WithTlsApplicationProtocols(new SslApplicationProtocol(AwsMqttProtocol)) : builder;
        }
    }

    /// <summary>Gets the MQTT user name of an Azure IoT Hub device.</summary>
    /// <param name="iotHubHostname">The host name of the IoT Hub.</param>
    /// <param name="deviceId">The device ID.</param>
    /// <returns>The user name.</returns>
    private static string GetIotHubUserName(string iotHubHostname, string deviceId) =>
        $"{iotHubHostname}/{deviceId}/?api-version=2021-04-12";
}
