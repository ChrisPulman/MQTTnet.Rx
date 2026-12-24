// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Diagnostics;

/// <summary>Verifies the texts of the connection test.</summary>
public sealed class DiagnosticTextTests
{
    /// <summary>The negotiated TLS version.</summary>
    private const string Protocol = "Tls13";

    /// <summary>Checks that common socket errors lead to a specific hint and others to the hint of the step.</summary>
    /// <param name="error">The error.</param>
    /// <param name="expected">A part of the hint.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(SocketError.ConnectionRefused, "no program accepts connections")]
    [Arguments(SocketError.HostNotFound, "The name is unknown")]
    [Arguments(SocketError.TimedOut, "did not answer")]
    [Arguments(SocketError.ProtocolNotSupported, "may be switched off")]
    public async Task SocketErrorsHaveHintsAsync(SocketError error, string expected) =>
        await Assert.That(DiagnosticFailure.FindHint(DiagnosticStage.Tcp, new IOException("outer", new SocketException((int)error)))).Contains(expected);

    /// <summary>Checks the hints for answers to a WebSocket request.</summary>
    /// <param name="message">The message of the exception.</param>
    /// <param name="expected">A part of the hint.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("The server returned status code '404' when status code '101' was expected.", "Nothing answers at this path")]
    [Arguments("The server returned status code '401' when status code '101' was expected.", "requires credentials")]
    [Arguments("The server returned status code '418' when status code '101' was expected.", "does not answer as a WebSocket server")]
    [Arguments("Unable to connect to the remote server", "does not answer as a WebSocket server")]
    [Arguments("Error 7", "does not answer as a WebSocket server")]
    public async Task HttpAnswersHaveHintsAsync(string message, string expected) =>
        await Assert.That(DiagnosticFailure.FindHint(DiagnosticStage.WebSocket, new WebSocketException(message))).Contains(expected);

    /// <summary>Checks that every step has a hint of its own and that TLS failures are explained.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EveryStepHasHintAsync()
    {
        HashSet<string> hints = [];
        var stages = Enum.GetValues<DiagnosticStage>();
        foreach (var stage in stages)
        {
            _ = hints.Add(DiagnosticFailure.FindHint(stage, new TimeoutException("late")));
            _ = hints.Add(DiagnosticStep.GetName(stage));
        }

        await Assert.That(hints).Count().IsEqualTo(stages.Length + stages.Length);
        await Assert.That(DiagnosticFailure.FindHint(DiagnosticStage.Tls, new AuthenticationException("a"))).Contains("TLS versions");
    }

    /// <summary>Checks that causes are added once.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DescriptionContainsCausesOnceAsync()
    {
        var exception = new InvalidOperationException("It failed. No route.", new IOException("No route.", new TimeoutException("Late.")));
        await Assert.That(DiagnosticFailure.Describe(exception)).IsEqualTo("It failed. No route. Late.");
    }

    /// <summary>Checks the copied text of a step.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ReportContainsHintAndDurationAsync()
    {
        const double milliseconds = 1.25;
        var failed = new DiagnosticStep(DiagnosticStage.Tcp, TimeSpan.FromMilliseconds(milliseconds), DiagnosticResult.Failed("Refused.", "Check the port."));
        await Assert.That(failed.ToReport()).IsEqualTo($"TCP: Failed (1.3 ms). Refused.{Environment.NewLine}  Hint: Check the port.");
        await Assert.That(failed.IsFailed).IsTrue();
        await Assert.That(failed.IsPassed || failed.IsWarning).IsFalse();
        var skipped = new DiagnosticStep(DiagnosticStage.Tls, TimeSpan.Zero, DiagnosticResult.Skipped("Not encrypted."));
        await Assert.That(skipped.ToReport()).IsEqualTo("TLS: Skipped. Not encrypted.");
    }

    /// <summary>Checks that certificate problems are explained once.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CertificateProblemsAreExplainedAsync()
    {
        using var certificate = TestCertificates.CreateServer(null);
        X509ChainStatusFlags[] flags =
        [
            X509ChainStatusFlags.UntrustedRoot,
            X509ChainStatusFlags.PartialChain,
            X509ChainStatusFlags.NotTimeValid,
            X509ChainStatusFlags.RevocationStatusUnknown,
            X509ChainStatusFlags.OfflineRevocation,
            X509ChainStatusFlags.Revoked,
            X509ChainStatusFlags.NotValidForUsage,
        ];
        var problems = Array.ConvertAll(flags, static flag => new X509ChainStatus { Status = flag, StatusInformation = "text " });
        var report = ServerCertificateReport.Create(certificate, problems, SslPolicyErrors.RemoteCertificateNameMismatch, DateTimeOffset.UnixEpoch);
        await Assert.That(report.Problems).StartsWith("The certificate was issued for another name. UntrustedRoot: text PartialChain: text");
        await Assert.That(report.Hint).StartsWith("Connect with a name of the certificate, or enter one as TLS target host: localhost, 127.0.0.1.");
        await Assert.That(report.Hint.Split("does not know the issuer")).Count().IsEqualTo(1 + 1);
        await Assert.That(report.Hint.Split("revocation server")).Count().IsEqualTo(1 + 1);
        await Assert.That(report.Hint).Contains("has withdrawn the certificate");
        await Assert.That(report.Hint).Contains("has expired or is not valid yet");
        await Assert.That(report.Hint).EndsWith("Check the certificate of the broker.");
        await Assert.That(report.Refuse().Hint).IsEqualTo(report.Hint);
        await Assert.That(report.Accept(Protocol, true).Outcome).IsEqualTo(DiagnosticOutcome.Passed);
        await Assert.That(report.Accept(Protocol, false).Outcome).IsEqualTo(DiagnosticOutcome.Warning);
    }

    /// <summary>Checks that a certificate without problems can be refused, for example by a wrong pinned thumbprint, and that its end is announced.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ValidCertificateCanBeRefusedAsync()
    {
        using var certificate = TestCertificates.CreateAuthority("Plant");
        var report = ServerCertificateReport.Create(certificate, [], SslPolicyErrors.None, new(certificate.NotAfter.AddDays(1)));
        await Assert.That(report.Description).Contains("Names: none.");
        await Assert.That(report.Refuse().Hint).Contains("pinned thumbprint");
        await Assert.That(report.Accept(Protocol, true).Hint).Contains("expires soon");
    }
}
