// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
using ServerCreate = MQTTnet.Rx.Server.Reactive.Create;
#else
using MQTTnet.Rx.Server;
using ServerCreate = MQTTnet.Rx.Server.Create;
#endif
using MQTTnet.Server;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies encrypted endpoints with in-memory certificates.</summary>
[NotInParallel(nameof(ServerTlsTests))]
public sealed class ServerTlsTests
{
    /// <summary>The common name of the broker certificate.</summary>
    private const string BrokerName = "broker";

    /// <summary>The identifier of the connecting client.</summary>
    private const string ClientId = "tls-client";

    /// <summary>Verifies that a client connects over TLS while the plain endpoint is closed.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EncryptedEndpoint_AcceptsTlsClientOnlyAsync()
    {
        using var certificate = TestCertificate.Create(BrokerName);
        var port = ServerTestSupport.ReservePort();
        var (server, subscription) = await ServerTestSupport.StartAsync(
            ServerCreate.MqttServerSignal(builder => ConfigureTls(builder, port).WithEncryptionCertificate(certificate).Build()));
        await using var lifetime = subscription;
        var validated = new SignalRecorder<ValidatingConnectionEventArgs>();
        await using var validation = await server.ObserveValidatingConnection().SubscribeAsync(validated, CancellationToken.None);

        using var client = await ServerTestSupport.ConnectAsync(port, ClientId, builder => UseTls(builder, certificate, null));
        var connection = await validated.NextAsync();

        await Assert.That(client.IsConnected).IsTrue();
        await Assert.That(connection.IsSecureConnection).IsTrue();
        await Assert.That(connection.ClientCertificate).IsNull();
        await Assert.That(async () => await ServerTestSupport.ConnectAsync(port, "plain-client")).Throws<Exception>();
    }

    /// <summary>Verifies that mutual TLS passes the client certificate to the connection validation.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task MutualTls_ExposesClientCertificateAsync()
    {
        using var certificate = TestCertificate.Create(BrokerName);
        using var clientCertificate = TestCertificate.Create("client");
        var port = ServerTestSupport.ReservePort();
        var (server, subscription) = await ServerTestSupport.StartAsync(
            CreateMutualTlsServers(port, certificate, clientCertificate));
        await using var lifetime = subscription;
        var validated = new SignalRecorder<ValidatingConnectionEventArgs>();
        await using var validation = await server.ObserveValidatingConnection().SubscribeAsync(validated, CancellationToken.None);

        using var client = await ServerTestSupport.ConnectAsync(
            port,
            ClientId,
            builder => UseTls(builder, certificate, clientCertificate));
        var connection = await validated.NextAsync();

        await Assert.That(client.IsConnected).IsTrue();
        await Assert.That(connection.IsSecureConnection).IsTrue();
        await Assert.That(connection.ClientCertificate!.Thumbprint).IsEqualTo(clientCertificate.Thumbprint);
    }

    /// <summary>Verifies that mutual TLS rejects missing and unknown client certificates.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task MutualTls_RejectsMissingAndUnknownCertificatesAsync()
    {
        using var certificate = TestCertificate.Create(BrokerName);
        using var knownCertificate = TestCertificate.Create("client");
        using var unknownCertificate = TestCertificate.Create("stranger");
        var port = ServerTestSupport.ReservePort();
        var (server, subscription) = await ServerTestSupport.StartAsync(
            CreateMutualTlsServers(port, certificate, knownCertificate));
        await using var lifetime = subscription;

        await Assert.That(async () => await ServerTestSupport.ConnectAsync(
                port,
                ClientId,
                builder => UseTls(builder, certificate, null)))
            .Throws<Exception>();
        await Assert.That(async () => await ServerTestSupport.ConnectAsync(
                port,
                ClientId,
                builder => UseTls(builder, certificate, unknownCertificate)))
            .Throws<Exception>();

        await Assert.That(await server.GetClientsAsync()).IsEmpty();
    }

    /// <summary>Verifies that a renewed certificate reaches new connections and keeps open ones.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task CertificateProvider_RenewsCertificateWithoutRestartAsync()
    {
        using var first = TestCertificate.Create("first");
        using var second = TestCertificate.Create("second");
        using var publicOnly = X509CertificateLoader.LoadCertificate(first.Export(X509ContentType.Cert));
        var provider = new MqttServerCertificateProvider(first);
        var port = ServerTestSupport.ReservePort();
        var (_, subscription) = await ServerTestSupport.StartAsync(
            ServerCreate.MqttServerSignal(builder => ConfigureTls(builder, port).WithEncryptionCertificate(provider).Build()));
        await using var lifetime = subscription;
        using var before = await ServerTestSupport.ConnectAsync(port, "before", builder => UseTls(builder, first, null));

        provider.Update(second);
        using var after = await ServerTestSupport.ConnectAsync(port, "after", builder => UseTls(builder, second, null));

        await Assert.That(before.IsConnected).IsTrue();
        await Assert.That(after.IsConnected).IsTrue();
        await Assert.That(() => provider.Update(publicOnly)).Throws<ArgumentException>();
        await Assert.That(provider.GetCertificate()).IsSameReferenceAs(second);
    }

    /// <summary>Creates a broker factory that accepts one client certificate.</summary>
    /// <param name="port">The loopback port.</param>
    /// <param name="certificate">The broker certificate.</param>
    /// <param name="accepted">The accepted client certificate.</param>
    /// <returns>The server factory sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> CreateMutualTlsServers(
        int port,
        X509Certificate2 certificate,
        X509Certificate2 accepted) =>
        ServerCreate.MqttServerSignal(builder => ConfigureTls(builder, port)
            .WithEncryptionCertificate(certificate)
            .WithClientCertificate((_, presented, _, _) => IsSame(presented, accepted))
            .Build());

    /// <summary>Opens only an encrypted loopback endpoint.</summary>
    /// <param name="builder">The server-options builder.</param>
    /// <param name="port">The loopback port.</param>
    /// <returns>The same builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttServerOptionsBuilder ConfigureTls(MqttServerOptionsBuilder builder, int port) => builder
        .WithoutDefaultEndpoint()
        .WithEncryptedEndpoint()
        .WithEncryptedEndpointPort(port)
        .WithEncryptedEndpointBoundIPAddress(IPAddress.Loopback)
        .WithEncryptedEndpointBoundIPV6Address(IPAddress.None)
        .WithEncryptionSslProtocol(SslProtocols.None);

    /// <summary>Connects over TLS and trusts exactly one broker certificate.</summary>
    /// <param name="builder">The client-options builder.</param>
    /// <param name="trusted">The trusted broker certificate.</param>
    /// <param name="clientCertificate">The client certificate, if any.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void UseTls(
        MqttClientOptionsBuilder builder,
        X509Certificate2 trusted,
        X509Certificate2? clientCertificate) =>
        builder.WithTlsOptions(options =>
        {
            _ = options
                .UseTls()
                .WithSslProtocols(SslProtocols.None)
                .WithCertificateValidationHandler(arguments =>
                    IsSame(arguments.Certificate, trusted));
            if (clientCertificate is not null)
            {
                _ = options.WithClientCertificates([clientCertificate]);
            }
        });

    /// <summary>Determines whether a presented certificate is the expected one.</summary>
    /// <param name="presented">The presented certificate, if any.</param>
    /// <param name="expected">The expected certificate.</param>
    /// <returns><see langword="true"/> when both certificates have the same content.</returns>
    private static bool IsSame(X509Certificate? presented, X509Certificate2 expected) =>
        presented is not null && presented.GetRawCertData().AsSpan().SequenceEqual(expected.RawData);
}
