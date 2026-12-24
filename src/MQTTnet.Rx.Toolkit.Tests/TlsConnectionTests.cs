// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the TLS options against a broker with a private certificate.</summary>
public sealed class TlsConnectionTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>Checks that a self-signed certificate needs an explicit permission.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task UntrustedCertificateNeedsPermissionAsync(CancellationToken cancellationToken)
    {
        using var certificate = TestCertificates.CreateServer(null);
        using var broker = await StartAsync(certificate);
        await using var session = new MqttToolkitSessionService();
        using var connection = CreateConnection(broker.Port);
        await Assert.That(() => session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken)).Throws<Exception>();
        connection.AllowUntrustedCertificates = true;
        await session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken);
        await Assert.That(session.LastConnect!.Result.ResultCode).IsEqualTo(MqttClientConnectResultCode.Success);
        connection.TlsTargetHost = "broker.example";
        await Assert.That(() => session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken)).Throws<Exception>();
    }

    /// <summary>Checks that a pinned certificate is accepted by its thumbprint with colons.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task PinnedCertificateIsAcceptedAsync(CancellationToken cancellationToken)
    {
        using var certificate = TestCertificates.CreateServer(null);
        using var broker = await StartAsync(certificate);
        await using var session = new MqttToolkitSessionService();
        using var connection = CreateConnection(broker.Port);
        connection.CertificateValidationMode = CertificateValidationMode.PinnedThumbprint;
        connection.PinnedServerCertificateThumbprint = TestCertificates.AddColons(certificate.Thumbprint);
        await session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken);
        await Assert.That(session.LastConnect!.Result.ResultCode).IsEqualTo(MqttClientConnectResultCode.Success);
    }

    /// <summary>Creates connection options for a TLS broker on this computer.</summary>
    /// <param name="port">The TLS port.</param>
    /// <returns>The options.</returns>
    private static ConnectionOptionsViewModel CreateConnection(int port) => new()
    {
        Host = IPAddress.Loopback.ToString(),
        Port = port,
        UseTls = true,
        TlsTargetHost = "localhost",
        RevocationMode = X509RevocationMode.NoCheck,
    };

    /// <summary>Starts a broker that accepts only TLS connections.</summary>
    /// <param name="certificate">The server certificate.</param>
    /// <returns>The running broker.</returns>
    private static async Task<TlsBroker> StartAsync(X509Certificate2 certificate)
    {
        var port = LoopbackBroker.FindPort();
        var server = new MqttServerFactory().CreateMqttServer(new MqttServerOptionsBuilder()
            .WithEncryptedEndpoint()
            .WithEncryptedEndpointPort(port)
            .WithEncryptedEndpointBoundIPAddress(IPAddress.Loopback)
            .WithEncryptedEndpointBoundIPV6Address(IPAddress.None)
            .WithEncryptionCertificate(certificate)
            .Build());
        await server.StartAsync();
        return new(server, port);
    }

    /// <summary>A broker with a TLS endpoint.</summary>
    /// <param name="Server">The server.</param>
    /// <param name="Port">The TLS port.</param>
    private sealed record TlsBroker(MqttServer Server, int Port) : IDisposable
    {
        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => Server.Dispose();
    }
}
