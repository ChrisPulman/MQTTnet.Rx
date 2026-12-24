// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides fluent extensions for configuring MQTT client connections.</summary>
/// <remarks>
/// These extensions simplify the configuration of MQTT client connections with various transport and security options.
/// All methods return the builder for fluent configuration.
/// </remarks>
public static class ClientOptionsExtensions
{
    /// <summary>The secure MQTT port.</summary>
    private const int SecureMqttPort = 8883;

    /// <summary>The default delay before reconnecting.</summary>
    private static readonly TimeSpan DefaultReconnectDelay = TimeSpan.FromSeconds(5);

    /// <summary>Provides connection-recovery extensions for observable MQTT clients.</summary>
    /// <param name="client">The observable sequence of MQTT clients to monitor.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Monitors connection state changes and automatically reconnects.</summary>
        /// <returns>An observable sequence that emits the client and handles reconnection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IMqttClient> WithAutoReconnect() => client.WithAutoReconnect(null, 0);

        /// <summary>Monitors connection state changes and automatically reconnects.</summary>
        /// <param name="reconnectDelay">The delay before attempting to reconnect.</param>
        /// <returns>An observable sequence that emits the client and handles reconnection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IMqttClient> WithAutoReconnect(TimeSpan? reconnectDelay) =>
            client.WithAutoReconnect(reconnectDelay, 0);

        /// <summary>Monitors connection state changes and automatically reconnects.</summary>
        /// <param name="reconnectDelay">The delay before attempting to reconnect.</param>
        /// <param name="maxReconnectAttempts">The maximum number of reconnect attempts; zero is unlimited.</param>
        /// <returns>An observable sequence that emits the client and handles reconnection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IMqttClient> WithAutoReconnect(
            TimeSpan? reconnectDelay,
            int maxReconnectAttempts) =>
            client.WithAutoReconnect(
                MqttReconnectPolicy.Fixed(reconnectDelay ?? DefaultReconnectDelay, maxReconnectAttempts),
                TimeProvider.System);

        /// <summary>Monitors connection state changes and reconnects as a policy allows.</summary>
        /// <param name="policy">Controls the delays and the number of attempts.</param>
        /// <returns>A sequence that emits each client after every successful connection.</returns>
        /// <remarks>A refused connection counts as a failed attempt. When the policy ends the attempts, the sequence
        /// fails with the last failure. It does not complete once it has emitted a client.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [OverloadResolutionPriority(-1)]
        public IObservable<IMqttClient> WithAutoReconnect(MqttReconnectPolicy policy) =>
            client.WithAutoReconnect(policy, TimeProvider.System);

        /// <summary>Monitors connection state changes and reconnects as a policy allows, using a time source.</summary>
        /// <param name="policy">Controls the delays and the number of attempts.</param>
        /// <param name="timeProvider">The time source for the delays and the connection timeout.</param>
        /// <returns>A sequence that emits each client after every successful connection.</returns>
        /// <remarks>A refused connection counts as a failed attempt. When the policy ends the attempts, the sequence
        /// fails with the last failure. It does not complete once it has emitted a client.</remarks>
        public IObservable<IMqttClient> WithAutoReconnect(MqttReconnectPolicy policy, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(policy);
            ArgumentNullException.ThrowIfNull(timeProvider);

            return Signal.Create<IMqttClient>(observer =>
                new AutoReconnectSubscription(observer, policy, timeProvider).Start(client));
        }
    }

    /// <summary>Provides configuration extensions for MQTT client option builders.</summary>
    /// <param name="builder">The MQTT client options builder to configure.</param>
    extension(MqttClientOptionsBuilder builder)
    {
        /// <summary>Configures TLS/SSL encryption for the MQTT connection.</summary>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithTlsEnabled()
        {
            ArgumentNullException.ThrowIfNull(builder);
            return builder.WithTlsOptions(static options => options.UseTls());
        }

        /// <summary>Configures TLS/SSL encryption with a client certificate.</summary>
        /// <param name="certificate">The client certificate to use for authentication.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithTlsClientCertificate(X509Certificate2 certificate)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(certificate);

            return builder.WithTlsOptions(options =>
                options.UseTls().WithClientCertificates([certificate]));
        }

        /// <summary>Configures TLS/SSL encryption with multiple client certificates.</summary>
        /// <param name="certificates">The collection of client certificates.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithTlsClientCertificates(
            X509Certificate2Collection certificates)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(certificates);

            return builder.WithTlsOptions(options =>
                options.UseTls().WithClientCertificates(certificates));
        }

        /// <summary>Configures TLS/SSL encryption with custom certificate validation.</summary>
        /// <param name="certificateValidationHandler">A callback that validates the server certificate.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithTlsCertificateValidation(
            Func<MqttClientCertificateValidationEventArgs, bool> certificateValidationHandler)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(certificateValidationHandler);

            return builder.WithTlsOptions(options =>
                options.UseTls().WithCertificateValidationHandler(certificateValidationHandler));
        }

        /// <summary>Configures TLS/SSL encryption with the specified protocol versions.</summary>
        /// <param name="sslProtocols">The SSL/TLS protocol versions to allow.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithTlsProtocols(SslProtocols sslProtocols)
        {
            ArgumentNullException.ThrowIfNull(builder);

            return builder.WithTlsOptions(options =>
                options.UseTls().WithSslProtocols(sslProtocols));
        }

        /// <summary>Configures TLS/SSL to trust all certificates.</summary>
        /// <returns>The configured options builder for method chaining.</returns>
        /// <remarks>
        /// WARNING: This should only be used in development or testing environments.
        /// Using this in production makes the connection vulnerable to man-in-the-middle attacks.
        /// </remarks>
        public MqttClientOptionsBuilder WithTlsTrustAllCertificates()
        {
            ArgumentNullException.ThrowIfNull(builder);

            return builder.WithTlsOptions(static options =>
                options
                    .UseTls()
                    .WithIgnoreCertificateChainErrors()
                    .WithIgnoreCertificateRevocationErrors()
                    .WithCertificateValidationHandler(static _ => true));
        }

        /// <summary>Configures the MQTT connection to use WebSocket transport.</summary>
        /// <param name="uri">The WebSocket URI.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithWebSocketUri(string uri)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(uri);

            return builder.WithWebSocketServer(options => options.WithUri(uri));
        }

        /// <summary>Configures username and password authentication for the MQTT connection.</summary>
        /// <param name="username">The username for authentication.</param>
        /// <param name="password">The password for authentication.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithUserCredentials(string username, string password)
        {
            ArgumentNullException.ThrowIfNull(builder);
            return builder.WithCredentials(username, password);
        }

        /// <summary>Configures username and password authentication with a binary password.</summary>
        /// <param name="username">The username for authentication.</param>
        /// <param name="password">The password as a byte array.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithUserCredentials(string username, byte[] password)
        {
            ArgumentNullException.ThrowIfNull(builder);
            return builder.WithCredentials(username, password);
        }

        /// <summary>Configures a clean MQTT session with no session-expiry interval.</summary>
        /// <returns>The configured options builder for method chaining.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttClientOptionsBuilder WithSessionOptions() => builder.WithSessionOptions(true, 0);

        /// <summary>Configures the MQTT session with no session-expiry interval.</summary>
        /// <param name="cleanStart">Whether to start with a clean session.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttClientOptionsBuilder WithSessionOptions(bool cleanStart) =>
            builder.WithSessionOptions(cleanStart, 0);

        /// <summary>Configures the MQTT session.</summary>
        /// <param name="cleanStart">Whether to start with a clean session.</param>
        /// <param name="sessionExpiryInterval">The session expiry interval in seconds.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithSessionOptions(
            bool cleanStart,
            uint sessionExpiryInterval)
        {
            ArgumentNullException.ThrowIfNull(builder);

            return builder
                .WithCleanStart(cleanStart)
                .WithSessionExpiryInterval(sessionExpiryInterval);
        }

        /// <summary>Configures no explicit keep-alive period or connection timeout.</summary>
        /// <returns>The configured options builder for method chaining.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttClientOptionsBuilder WithConnectionSettings() =>
            builder.WithConnectionSettings(null, null);

        /// <summary>Configures the MQTT connection keep-alive period.</summary>
        /// <param name="keepAlivePeriod">The keep-alive period.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public MqttClientOptionsBuilder WithConnectionSettings(TimeSpan? keepAlivePeriod) =>
            builder.WithConnectionSettings(keepAlivePeriod, null);

        /// <summary>Configures MQTT connection keep-alive and timeout settings.</summary>
        /// <param name="keepAlivePeriod">The keep-alive period.</param>
        /// <param name="timeout">The connection timeout.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder WithConnectionSettings(
            TimeSpan? keepAlivePeriod,
            TimeSpan? timeout)
        {
            ArgumentNullException.ThrowIfNull(builder);

            if (keepAlivePeriod.HasValue)
            {
                _ = builder.WithKeepAlivePeriod(keepAlivePeriod.Value);
            }

            if (timeout.HasValue)
            {
                _ = builder.WithTimeout(timeout.Value);
            }

            return builder;
        }

        /// <summary>Configures the MQTT connection for Azure IoT Hub.</summary>
        /// <param name="iotHubHostname">The IoT Hub hostname.</param>
        /// <param name="deviceId">The device ID.</param>
        /// <param name="sasToken">The SAS token for authentication.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder ForAzureIotHub(
            string iotHubHostname,
            string deviceId,
            string sasToken)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(iotHubHostname);
            ArgumentNullException.ThrowIfNull(deviceId);
            ArgumentNullException.ThrowIfNull(sasToken);

            return builder
                .WithTcpServer(iotHubHostname, SecureMqttPort)
                .WithTlsOptions(static options => options.UseTls())
                .WithCredentials($"{iotHubHostname}/{deviceId}/?api-version=2021-04-12", sasToken)
                .WithClientId(deviceId)
                .WithProtocolVersion(MQTTnet.Formatter.MqttProtocolVersion.V311);
        }

        /// <summary>Configures the MQTT connection for Azure Event Grid.</summary>
        /// <param name="hostname">The Event Grid namespace MQTT hostname.</param>
        /// <param name="clientId">The client ID.</param>
        /// <param name="authenticationName">The client authentication name.</param>
        /// <param name="certificate">The client certificate for authentication.</param>
        /// <returns>The configured options builder for method chaining.</returns>
        public MqttClientOptionsBuilder ForAzureEventGrid(
            string hostname,
            string clientId,
            string authenticationName,
            X509Certificate2 certificate)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(hostname);
            ArgumentNullException.ThrowIfNull(clientId);
            ArgumentNullException.ThrowIfNull(authenticationName);
            ArgumentNullException.ThrowIfNull(certificate);

            return builder
                .WithTcpServer(hostname, SecureMqttPort)
                .WithClientId(clientId)
                .WithCredentials(authenticationName, string.Empty)
                .WithTlsClientCertificate(certificate);
        }
    }
}
