// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace MQTTnet.Rx.Toolkit.Security;

/// <summary>Validates server certificates with the TLS settings that MQTTnet does not apply itself.</summary>
/// <param name="settings">The certificate settings.</param>
internal sealed class ServerCertificateValidator(ServerCertificateSettings settings)
{
    /// <summary>Identifies certificates issued for TLS servers.</summary>
    private const string ServerAuthenticationUsage = "1.3.6.1.5.5.7.3.1";

    /// <summary>Validates a certificate. A certificate for another host name is always refused.</summary>
    /// <param name="args">The certificate and the result of the system validation.</param>
    /// <returns><see langword="true"/> when the settings accept the certificate.</returns>
    internal bool Validate(MqttClientCertificateValidationEventArgs args)
    {
        if (args.Certificate is not X509Certificate2 certificate
            || (args.SslPolicyErrors & ~SslPolicyErrors.RemoteCertificateChainErrors) != SslPolicyErrors.None)
        {
            return false;
        }

        if (settings.IgnoreChainErrors)
        {
            return true;
        }

        if (settings.RebuildChain)
        {
            using var chain = CreateChain(args.Chain);
            return chain.Build(certificate) || AreAccepted(chain.ChainStatus);
        }

        return args.SslPolicyErrors == SslPolicyErrors.None || AreAccepted(args.Chain.ChainStatus);
    }

    /// <summary>Determines whether the settings accept every problem of a certificate chain.</summary>
    /// <param name="problems">The problems found in the chain.</param>
    /// <returns><see langword="true"/> when every problem is accepted.</returns>
    internal bool AreAccepted(X509ChainStatus[] problems)
    {
        foreach (var problem in problems)
        {
            var isAccepted = problem.Status switch
            {
                X509ChainStatusFlags.Revoked => settings.IgnoreRevocationErrors,
                X509ChainStatusFlags.RevocationStatusUnknown or X509ChainStatusFlags.OfflineRevocation =>
                    settings.IgnoreRevocationErrors || settings.AllowUntrusted,
                _ => settings.AllowUntrusted,
            };
            if (!isAccepted)
            {
                return false;
            }
        }

        return problems.Length != 0;
    }

    /// <summary>Creates a chain with the configured trust and revocation settings.</summary>
    /// <param name="received">The chain that contains the intermediate certificates sent by the server.</param>
    /// <returns>The caller-owned chain.</returns>
    internal X509Chain CreateChain(X509Chain received)
    {
        var chain = new X509Chain();
        var policy = chain.ChainPolicy;
        policy.RevocationMode = settings.IgnoreRevocationErrors ? X509RevocationMode.NoCheck : settings.RevocationMode;
        _ = policy.ApplicationPolicy.Add(new(ServerAuthenticationUsage));
        foreach (var element in received.ChainElements)
        {
            _ = policy.ExtraStore.Add(element.Certificate);
        }

        if (settings.Trusted.Count > 0)
        {
            policy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            policy.VerificationFlags = X509VerificationFlags.IgnoreEndRevocationUnknown;
            policy.CustomTrustStore.AddRange(settings.Trusted);
        }

        return chain;
    }
}
