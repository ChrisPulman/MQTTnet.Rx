// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Toolkit.Security;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies which server certificates the system validation accepts.</summary>
public sealed class ServerCertificateValidatorTests
{
    /// <summary>Checks that a private authority is accepted only when it is trusted.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RebuiltChainUsesTrustedAuthoritiesAsync()
    {
        using var authority = TestCertificates.CreateAuthority("Plant CA");
        using var other = TestCertificates.CreateAuthority("Other CA");
        using var server = TestCertificates.CreateServer(authority);
        await Assert.That(ValidateRebuilt(CreateSettings([authority]), server)).IsTrue();
        await Assert.That(ValidateRebuilt(CreateSettings([other]), server)).IsFalse();
        await Assert.That(ValidateRebuilt(CreateSettings([]), server)).IsFalse();
        await Assert.That(ValidateRebuilt(CreateSettings([]) with { AllowUntrusted = true }, server)).IsTrue();
        await Assert.That(ValidateRebuilt(CreateSettings([]) with { IgnoreChainErrors = true }, server)).IsTrue();
        await Assert.That(ValidateRebuilt(CreateSettings([authority]) with { IgnoreRevocationErrors = true }, server)).IsTrue();
    }

    /// <summary>Checks that no option accepts a certificate for another host or a missing certificate.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task IdentityErrorsAreAlwaysRefusedAsync()
    {
        using var server = TestCertificates.CreateServer(null);
        using var chain = new X509Chain();
        var validator = new ServerCertificateValidator(CreateSettings([]) with { AllowUntrusted = true, IgnoreChainErrors = true });
        var channel = new MqttClientTcpOptions();
        const SslPolicyErrors mismatch = SslPolicyErrors.RemoteCertificateNameMismatch | SslPolicyErrors.RemoteCertificateChainErrors;
        await Assert.That(validator.Validate(new(server, chain, mismatch, channel))).IsFalse();
        await Assert.That(validator.Validate(new(null, chain, SslPolicyErrors.None, channel))).IsFalse();
        await Assert.That(validator.Validate(new(server, chain, SslPolicyErrors.RemoteCertificateChainErrors, channel))).IsTrue();
    }

    /// <summary>Checks the result when the received chain is evaluated.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ReceivedChainIsEvaluatedForTcpAsync()
    {
        using var server = TestCertificates.CreateServer(null);
        using var chain = new X509Chain();
        await Assert.That(chain.Build(server)).IsFalse();
        var settings = CreateSettings([]) with { RebuildChain = false };
        var refused = new ServerCertificateValidator(settings);
        var accepted = new ServerCertificateValidator(settings with { AllowUntrusted = true });
        await Assert.That(refused.Validate(new(server, chain, SslPolicyErrors.RemoteCertificateChainErrors, new MqttClientTcpOptions()))).IsFalse();
        await Assert.That(refused.Validate(new(server, chain, SslPolicyErrors.None, new MqttClientTcpOptions()))).IsTrue();
        await Assert.That(accepted.Validate(new(server, chain, SslPolicyErrors.RemoteCertificateChainErrors, new MqttClientTcpOptions()))).IsTrue();
    }

    /// <summary>Checks that an unknown revocation state is tolerated only for private authorities, which often publish no revocation list.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnknownRevocationNeedsPrivateAuthorityAsync()
    {
        using var authority = TestCertificates.CreateAuthority("Plant CA");
        using var received = new X509Chain();
        using var system = new ServerCertificateValidator(CreateSettings([])).CreateChain(received);
        using var custom = new ServerCertificateValidator(CreateSettings([authority])).CreateChain(received);
        await Assert.That(system.ChainPolicy.VerificationFlags).IsEqualTo(X509VerificationFlags.NoFlag);
        await Assert.That(system.ChainPolicy.TrustMode).IsEqualTo(X509ChainTrustMode.System);
        await Assert.That(custom.ChainPolicy.VerificationFlags).IsEqualTo(X509VerificationFlags.IgnoreEndRevocationUnknown);
        await Assert.That(custom.ChainPolicy.TrustMode).IsEqualTo(X509ChainTrustMode.CustomRootTrust);
    }

    /// <summary>Checks which options accept a chain problem.</summary>
    /// <param name="problem">The chain problem.</param>
    /// <param name="allowUntrusted">Whether untrusted certificates are allowed.</param>
    /// <param name="ignoreRevocation">Whether revocation errors are ignored.</param>
    /// <param name="expected">Whether the certificate is accepted.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(X509ChainStatusFlags.Revoked, true, false, false)]
    [Arguments(X509ChainStatusFlags.Revoked, false, true, true)]
    [Arguments(X509ChainStatusFlags.RevocationStatusUnknown, false, false, false)]
    [Arguments(X509ChainStatusFlags.RevocationStatusUnknown, true, false, true)]
    [Arguments(X509ChainStatusFlags.OfflineRevocation, false, true, true)]
    [Arguments(X509ChainStatusFlags.UntrustedRoot, false, true, false)]
    [Arguments(X509ChainStatusFlags.UntrustedRoot, true, false, true)]
    public async Task ChainProblemsFollowOptionsAsync(X509ChainStatusFlags problem, bool allowUntrusted, bool ignoreRevocation, bool expected)
    {
        var validator = new ServerCertificateValidator(CreateSettings([]) with { AllowUntrusted = allowUntrusted, IgnoreRevocationErrors = ignoreRevocation });
        await Assert.That(validator.AreAccepted([new() { Status = problem }])).IsEqualTo(expected);
        await Assert.That(validator.AreAccepted([])).IsFalse();
    }

    /// <summary>Creates strict settings that rebuild the chain without a network.</summary>
    /// <param name="trusted">The trusted authorities.</param>
    /// <returns>The settings.</returns>
    private static ServerCertificateSettings CreateSettings(X509Certificate2Collection trusted) =>
        new(false, false, false, X509RevocationMode.NoCheck, trusted, true);

    /// <summary>Validates a certificate that the system does not trust.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="server">The server certificate.</param>
    /// <returns>Whether the certificate is accepted.</returns>
    private static bool ValidateRebuilt(ServerCertificateSettings settings, X509Certificate2 server)
    {
        using var received = new X509Chain();
        _ = received.Build(server);
        return new ServerCertificateValidator(settings).Validate(
            new(server, received, SslPolicyErrors.RemoteCertificateChainErrors, new MqttClientWebSocketOptions()));
    }
}
