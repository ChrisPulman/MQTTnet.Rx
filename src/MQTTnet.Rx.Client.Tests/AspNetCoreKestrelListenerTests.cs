// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.AspNetCore.Reactive;
#else
using MQTTnet.Rx.AspNetCore;
#endif
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies MQTT listeners that run in Kestrel without HTTP.</summary>
[NotInParallel(nameof(AspNetCoreKestrelListenerTests))]
public sealed class AspNetCoreKestrelListenerTests
{
    /// <summary>The identifier of the connecting client.</summary>
    private const string ClientId = "kestrel";

    /// <summary>Verifies the unencrypted listeners.</summary>
    /// <param name="isAnyAddress">Whether to listen on every address.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ListenMqtt_AcceptsTcpClientsAsync(bool isAnyAddress)
    {
        await using var host = await StartAsync((options, port) => _ = isAnyAddress
            ? options.ListenMqtt(port)
            : options.ListenMqtt(new IPEndPoint(IPAddress.Loopback, port)));

        using var client = await ServerTestSupport.ConnectAsync(host.GetUri("tcp", string.Empty).Port, ClientId);

        await Assert.That(client.IsConnected).IsTrue();
    }

    /// <summary>Verifies the encrypted listeners with a required client certificate.</summary>
    /// <param name="isAnyAddress">Whether to listen on every address.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ListenMqttTls_AcceptsClientsWithCertificateAsync(bool isAnyAddress)
    {
        using var certificate = TestCertificate.Create("broker");
        using var clientCertificate = TestCertificate.Create(ClientId);
        void Configure(HttpsConnectionAdapterOptions options)
        {
            options.ServerCertificate = certificate;
            options.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
            options.ClientCertificateValidation = (presented, _, _) => IsSame(presented, clientCertificate);
        }

        await using var host = await StartAsync((options, port) => _ = isAnyAddress
            ? options.ListenMqttTls(port, Configure)
            : options.ListenMqttTls(new IPEndPoint(IPAddress.Loopback, port), Configure));
        var listenerPort = host.GetUri("tcp", string.Empty).Port;

        using var client = await ServerTestSupport.ConnectAsync(
            listenerPort,
            ClientId,
            builder => UseTls(builder, certificate, [clientCertificate]));

        await Assert.That(client.IsConnected).IsTrue();
        await Assert.That(async () => await ServerTestSupport.ConnectAsync(
                listenerPort,
                ClientId,
                builder => UseTls(builder, certificate, [])))
            .Throws<Exception>();
    }

    /// <summary>Starts a broker behind a Kestrel listener.</summary>
    /// <param name="listen">Opens the listener.</param>
    /// <returns>The running host.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<MqttWebHost> StartAsync(Action<KestrelServerOptions, int> listen) =>
        MqttWebHost.StartAsync(
            static services => services.WithMqttServer(static options => options.WithoutDefaultEndpoint()),
            listen,
            static _ => { });

    /// <summary>Connects over TLS and trusts exactly one broker certificate.</summary>
    /// <param name="builder">The client-options builder.</param>
    /// <param name="trusted">The trusted broker certificate.</param>
    /// <param name="clientCertificates">The client certificates.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void UseTls(
        MqttClientOptionsBuilder builder,
        X509Certificate2 trusted,
        List<X509Certificate2> clientCertificates) =>
        builder.WithTlsOptions(options => options
            .UseTls()
            .WithClientCertificates(clientCertificates)
            .WithCertificateValidationHandler(arguments => IsSame(arguments.Certificate, trusted)));

    /// <summary>Determines whether a presented certificate is the expected one.</summary>
    /// <param name="presented">The presented certificate.</param>
    /// <param name="expected">The expected certificate.</param>
    /// <returns><see langword="true"/> when both certificates have the same content.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsSame(X509Certificate presented, X509Certificate2 expected) =>
        presented.GetRawCertData().AsSpan().SequenceEqual(expected.RawData);
}
