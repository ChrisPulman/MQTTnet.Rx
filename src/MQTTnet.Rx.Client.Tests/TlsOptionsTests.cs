// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Security;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Server;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the TLS and cloud helpers of the client options builder.</summary>
public sealed class TlsOptionsTests
{
    /// <summary>The host name of the test certificates.</summary>
    private const string HostName = "localhost";

    /// <summary>The number of ports to try for the broker.</summary>
    private const int MaximumBindAttempts = 8;

    /// <summary>The port of MQTT over TLS.</summary>
    private const int SecureMqttPort = 8883;

    /// <summary>The port of HTTPS.</summary>
    private const int HttpsPort = 443;

    /// <summary>The longest time to wait for the broker.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The helpers that set independent options, with a check for each of them.</summary>
    private static readonly (Action<MqttClientOptionsBuilder> Apply, Func<MqttClientTlsOptions, bool> IsApplied)[] Helpers =
    [
        (static builder => builder.WithTlsEnabled(), static tls => tls.UseTls),
        (static builder => builder.WithTlsClientCertificates([]), static tls => tls.ClientCertificatesProvider is not null),
        (static builder => builder.WithTlsCertificateValidation(static _ => false), static tls => tls.CertificateValidationHandler is not null),
        (static builder => builder.WithTlsProtocols(SslProtocols.None), static tls => tls.SslProtocol == SslProtocols.None),
        (static builder => builder.WithTlsTrustAllCertificates(), static tls => tls is { IgnoreCertificateChainErrors: true, IgnoreCertificateRevocationErrors: true }),
        (static builder => builder.WithTls(static tls => tls.WithAllowRenegotiation(false)), static tls => !tls.AllowRenegotiation),
        (static builder => builder.WithTlsTargetHost(HostName), static tls => tls.TargetHost == HostName),
        (static builder => builder.WithTlsTrustChain([]), static tls => tls.TrustChain is not null),
        (static builder => builder.WithTlsRevocationMode(X509RevocationMode.NoCheck), static tls => tls.RevocationMode == X509RevocationMode.NoCheck),
        (static builder => builder.WithTlsApplicationProtocols(SslApplicationProtocol.Http11), static tls => tls.ApplicationProtocols is [_]),
        (static builder => builder.WithTlsCertificateSelection(static args => args.LocalCertificates[0]), static tls => tls.CertificateSelectionHandler is not null),
    ];

    /// <summary>Verifies that no helper discards the settings of another one.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task HelpersKeepEarlierSettingsAsync()
    {
        foreach (var first in Helpers)
        {
            foreach (var second in Helpers)
            {
                var builder = CreateBuilder(SecureMqttPort);
                first.Apply(builder);
                second.Apply(builder);
                var settings = builder.Build().ChannelOptions.TlsOptions;

                await Assert.That(settings.UseTls && first.IsApplied(settings) && second.IsApplied(settings)).IsTrue();
            }
        }
    }

    /// <summary>Verifies that a broker with mutual TLS accepts the combined settings.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MutualTlsUsesEverySettingAsync()
    {
        using var serverCertificate = CreateCertificate();
        using var clientCertificate = CreateCertificate();
        var presented = string.Empty;
        using var server = await StartServerAsync(
            serverCertificate,
            (_, certificate, _, _) =>
            {
                presented = certificate?.GetCertHashString();
                return presented == clientCertificate.Thumbprint;
            });
        var pinned = false;
        using var client = new MqttClientFactory().CreateMqttClient();

        var options = CreateBuilder(server.Port)
            .WithTlsEnabled()
            .WithTlsProtocols(SslProtocols.None)
            .WithTlsClientCertificatesProvider(() => [clientCertificate])
            .WithTlsCertificateSelection(static args => args.LocalCertificates[0])
            .WithTlsTargetHost(HostName)
            .WithTlsTrustChain([serverCertificate])
            .WithTlsRevocationMode(X509RevocationMode.NoCheck)
            .WithTlsCertificateValidation(args => pinned = args.SslPolicyErrors == SslPolicyErrors.None)
            .Build();
        var result = await client.ConnectAsync(options).WaitAsync(OperationTimeout);

        await Assert.That(result.ResultCode).IsEqualTo(MqttClientConnectResultCode.Success);
        await Assert.That(presented).IsEqualTo(clientCertificate.Thumbprint);
        await Assert.That(pinned).IsTrue();
    }

    /// <summary>Verifies that a later helper does not disable certificate pinning.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RejectedServerCertificateEndsTheConnectionAsync()
    {
        using var certificate = CreateCertificate();
        using var server = await StartServerAsync(certificate, null);
        using var client = new MqttClientFactory().CreateMqttClient();
        var validations = 0;
        var options = CreateBuilder(server.Port)
            .WithTlsTrustAllCertificates()
            .WithTlsCertificateValidation(_ =>
            {
                validations++;
                return false;
            })
            .WithTlsProtocols(SslProtocols.None)
            .Build();

        await Assert.That(async () => await client.ConnectAsync(options).WaitAsync(OperationTimeout)).Throws<Exception>();
        await Assert.That(validations).IsEqualTo(1);
    }

    /// <summary>Verifies both ports of AWS IoT Core.</summary>
    /// <param name="useAlpn443">Whether to use port 443.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AwsIotCoreUsesTheClientCertificateAsync(bool useAlpn443)
    {
        const string Endpoint = "example-ats.iot.eu-west-1.amazonaws.com";
        const string ClientId = "device-1";
        using var certificate = CreateCertificate();

        var options = new MqttClientOptionsBuilder().ForAwsIotCore(Endpoint, ClientId, certificate, useAlpn443).Build();

        var channel = (MqttClientTcpOptions)options.ChannelOptions;
        await Assert.That(channel.RemoteEndpoint).IsEqualTo(new DnsEndPoint(Endpoint, useAlpn443 ? HttpsPort : SecureMqttPort));
        await Assert.That(options.ClientId).IsEqualTo(ClientId);
        await Assert.That(channel.TlsOptions.ClientCertificatesProvider.GetCertificates()[0]).IsSameReferenceAs(certificate);
        await Assert.That(channel.TlsOptions.ApplicationProtocols?[0].ToString()).IsEqualTo(useAlpn443 ? "x-amzn-mqtt-ca" : null);
    }

    /// <summary>Verifies the argument checks.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ArgumentsAreCheckedAsync()
    {
        var builder = CreateBuilder(SecureMqttPort);
        MqttClientOptionsBuilder missing = null!;
        using var certificate = CreateCertificate();

        await Assert.That(() => missing.WithTlsEnabled()).Throws<ArgumentNullException>();
        await Assert.That(() => missing.WithTls(static _ => { })).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithTls(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithTlsTargetHost(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithTlsTrustChain(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithTlsApplicationProtocols(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithTlsCertificateSelection(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithTlsClientCertificatesProvider(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.ForAwsIotCore(null!, HostName, certificate, false)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.ForAwsIotCore(HostName, null!, certificate, false)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.ForAwsIotCore(HostName, HostName, null!, false)).Throws<ArgumentNullException>();
    }

    /// <summary>Creates a builder for a broker on the loopback interface.</summary>
    /// <param name="port">The port.</param>
    /// <returns>The builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptionsBuilder CreateBuilder(int port) =>
        new MqttClientOptionsBuilder().WithTcpServer(IPAddress.Loopback.ToString(), port);

    /// <summary>Creates a self-signed certificate with a private key.</summary>
    /// <returns>The certificate.</returns>
    private static X509Certificate2 CreateCertificate()
    {
        using var key = RSA.Create();
        var request = new CertificateRequest($"CN={HostName}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(HostName);
        request.CertificateExtensions.Add(names.Build());
        var now = TimeProvider.System.GetUtcNow();
        using var certificate = request.CreateSelfSigned(now.AddHours(-1), now.AddHours(1));
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }

    /// <summary>Starts a broker that accepts only TLS connections.</summary>
    /// <param name="certificate">The server certificate.</param>
    /// <param name="validateClient">Validates client certificates, or <see langword="null"/> to ask for none.</param>
    /// <returns>The running broker.</returns>
    /// <exception cref="InvalidOperationException">No port was available.</exception>
    private static async Task<TlsServer> StartServerAsync(
        X509Certificate2 certificate,
        RemoteCertificateValidationCallback? validateClient)
    {
        for (var attempt = 0; attempt < MaximumBindAttempts; attempt++)
        {
            using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            var builder = new MqttServerOptionsBuilder().WithoutDefaultEndpoint().WithEncryptedEndpoint()
                .WithEncryptedEndpointBoundIPAddress(IPAddress.Loopback).WithEncryptedEndpointBoundIPV6Address(IPAddress.None)
                .WithEncryptedEndpointPort(port).WithEncryptionCertificate(certificate);
            var options = (validateClient is null ? builder : builder.WithClientCertificate(validateClient)).Build();
            var server = new MqttServerFactory().CreateMqttServer(options);
            try
            {
                await server.StartAsync().WaitAsync(OperationTimeout);
                return new(server, port);
            }
            catch (System.Net.Sockets.SocketException)
            {
                server.Dispose();
            }
        }

        throw new InvalidOperationException("No port was available for the broker.");
    }

    /// <summary>Owns a running broker.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="port">The port of the broker.</param>
    private sealed class TlsServer(MqttServer server, int port) : IDisposable
    {
        /// <summary>Gets the port of the broker.</summary>
        public int Port { get; } = port;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => server.Dispose();
    }
}
