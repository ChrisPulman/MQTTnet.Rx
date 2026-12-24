// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests.Diagnostics;

/// <summary>Verifies the TLS step of the connection test. Each test compares it with the CONNECT of a real client.</summary>
public sealed class TlsDiagnosticsTests
{
    /// <summary>Ends a test that waits too long.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The name in the certificate.</summary>
    private const string Host = "localhost";

    /// <summary>Checks that an unknown issuer is explained and that a permission turns the failure into a warning.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task UnknownIssuerIsExplainedAsync(CancellationToken cancellationToken)
    {
        using var certificate = TestCertificates.CreateServer(null);
        using var broker = await TlsLoopbackBroker.StartAsync(certificate);
        using var connection = CreateConnection(broker);
        var refused = await RunAsync(connection, false, cancellationToken);
        await Assert.That(refused.Detail).StartsWith("The settings refuse the certificate.");
        await Assert.That(refused.Detail).Contains("Certificate CN=localhost, issued by CN=localhost, valid until ");
        await Assert.That(refused.Hint).Contains("does not know the issuer");
        connection.IgnoreCertificateChainErrors = true;
        var ignored = await RunAsync(connection, false, cancellationToken);
        await Assert.That(ignored.IsWarning).IsTrue();
        await Assert.That(ignored.Detail).StartsWith("The settings accept the certificate, but it has a problem.");
        connection.TlsTargetHost = "broker.example";
        var otherName = await RunAsync(connection, false, cancellationToken);
        await Assert.That(otherName.IsFailed).IsTrue();
        await Assert.That(otherName.Hint).Contains("Connect with a name of the certificate");
    }

    /// <summary>Checks that a trusted issuer passes and that the end of the validity is announced.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task TrustedIssuerPassesAsync(CancellationToken cancellationToken)
    {
        using var directory = new TemporaryDirectory();
        using var authority = TestCertificates.CreateAuthority("Plant");
        using var certificate = TestCertificates.CreateServer(authority);
        using var broker = await TlsLoopbackBroker.StartAsync(certificate);
        using var connection = CreateConnection(broker);
        connection.TrustChainCertificatePaths = directory.CreateFilePath("authority.pem");
        await File.WriteAllTextAsync(connection.TrustChainCertificatePaths, authority.ExportCertificatePem(), cancellationToken);
        connection.TlsApplicationProtocols = "mqtt";
        connection.IgnoreCertificateRevocationErrors = true;
        var passed = await RunAsync(connection, true, cancellationToken);
        await Assert.That(passed.IsPassed).IsTrue();
        await Assert.That(passed.Detail).StartsWith("Tls1");
        await Assert.That(passed.Detail).Contains("issued by CN=Plant");
        var expiring = await RunAsync(connection, false, cancellationToken);
        await Assert.That(expiring.Hint).Contains("expires soon");
    }

    /// <summary>Checks that a pinned certificate needs no known issuer and that the configured client certificate is offered.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task PinnedCertificatePassesAsync(CancellationToken cancellationToken)
    {
        using var certificate = TestCertificates.CreateServer(null);
        using var broker = await TlsLoopbackBroker.StartAsync(certificate);
        using var connection = CreateConnection(broker);
        connection.CertificateValidationMode = CertificateValidationMode.PinnedThumbprint;
        connection.PinnedServerCertificateThumbprint = certificate.Thumbprint;
        connection.ClientCertificateSource = ClientCertificateSource.Provider;
        connection.ClientCertificateProvider = () => [certificate];
        connection.CertificateSelectionMode = CertificateSelectionMode.First;
        await Assert.That((await RunAsync(connection, true, cancellationToken)).IsPassed).IsTrue();
        connection.PinnedServerCertificateThumbprint = new('A', certificate.Thumbprint.Length);
        await Assert.That((await RunAsync(connection, true, cancellationToken)).IsFailed).IsTrue();
    }

    /// <summary>Checks a WebSocket address with TLS.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task WebSocketCertificateIsCheckedAsync(CancellationToken cancellationToken)
    {
        using var certificate = TestCertificates.CreateServer(null);
        using var broker = await TlsLoopbackBroker.StartAsync(certificate);
        var options = new MqttClientOptionsBuilder().WithWebSocketServer(server => server.WithUri($"wss://{Host}:{broker.Port}/mqtt")).Build();
        List<DiagnosticStep> steps = [];
        await new ConnectionDiagnostics(options, string.Empty, TimeProvider.System, steps.Add).RunAsync(cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Tls].Hint).Contains("does not know the issuer");
    }

    /// <summary>Checks that a port without TLS is explained.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task PortWithoutTlsIsExplainedAsync(CancellationToken cancellationToken)
    {
        await using var listener = new LoopbackListener("HTTP/1.1 400 Bad Request\r\n\r\n"u8.ToArray());
        using var connection = new ConnectionOptionsViewModel { Host = Host, Port = listener.Port, UseTls = true };
        var options = connection.BuildClientOptions();
        List<DiagnosticStep> steps = [];
        await new ConnectionDiagnostics(options, string.Empty, TimeProvider.System, steps.Add).RunAsync(cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Tls].IsFailed).IsTrue();
        await Assert.That(steps[(int)DiagnosticStage.Tls].Hint).Contains("the server does not use TLS on this port");
    }

    /// <summary>Creates connection options for a TLS broker on this computer.</summary>
    /// <param name="broker">The broker.</param>
    /// <returns>The options.</returns>
    private static ConnectionOptionsViewModel CreateConnection(TlsLoopbackBroker broker) => new()
    {
        Host = IPAddress.Loopback.ToString(),
        Port = broker.Port,
        UseTls = true,
        TlsTargetHost = Host,
        RevocationMode = X509RevocationMode.NoCheck,
    };

    /// <summary>Runs the connection test and checks that CONNECT is reached only when TLS works.</summary>
    /// <param name="connection">The settings.</param>
    /// <param name="usesOldClock">Whether the clock is far before the end of the certificate.</param>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>The TLS step.</returns>
    private static async Task<DiagnosticStep> RunAsync(ConnectionOptionsViewModel connection, bool usesOldClock, CancellationToken cancellationToken)
    {
        List<DiagnosticStep> steps = [];
        var clock = usesOldClock ? new ManualTimeProvider() : TimeProvider.System;
        await new ConnectionDiagnostics(connection.BuildClientOptions(), string.Empty, clock, steps.Add) { ChecksTrust = !connection.IgnoreCertificateChainErrors }
            .RunAsync(cancellationToken);
        var step = steps[(int)DiagnosticStage.Tls];
        await Assert.That(steps[(int)DiagnosticStage.Connect].IsPassed).IsEqualTo(!step.IsFailed);
        return step;
    }
}
