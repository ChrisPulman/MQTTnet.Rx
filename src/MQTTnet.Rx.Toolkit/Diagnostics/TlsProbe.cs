// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Negotiates TLS with the settings of a client and reports the server certificate.</summary>
/// <param name="target">The endpoint, which uses TLS.</param>
/// <param name="channel">The channel options passed to the certificate handlers.</param>
/// <param name="checksTrust">Whether the settings check the issuer or the thumbprint of the certificate.</param>
/// <param name="timeProvider">The clock used for the validity of the certificate.</param>
internal sealed class TlsProbe(DiagnosticTarget target, IMqttClientChannelOptions channel, bool checksTrust, TimeProvider timeProvider)
{
    /// <summary>Stores the TLS settings.</summary>
    private readonly MqttClientTlsOptions _tls = target.Tls!;

    /// <summary>Stores whether the settings refuse the certificate.</summary>
    private bool _isRefused;

    /// <summary>Stores the report created during the handshake.</summary>
    private ServerCertificateReport? _report;

    /// <summary>Negotiates TLS. No application data is sent.</summary>
    /// <param name="stream">The connected stream, which this method closes.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The findings.</returns>
    internal async Task<DiagnosticResult> RunAsync(Stream stream, CancellationToken cancellationToken)
    {
        await using var secured = new SslStream(stream, false);
        try
        {
            await secured.AuthenticateAsClientAsync(CreateOptions(), cancellationToken).ConfigureAwait(false);
        }
        catch (AuthenticationException) when (_isRefused)
        {
            // The settings refuse the certificate, which the report explains.
            return _report!.Refuse();
        }

        return _report!.Accept($"{secured.SslProtocol}, {secured.NegotiatedCipherSuite}", checksTrust);
    }

    /// <summary>Determines whether the settings accept the certificate, with the rules that MQTTnet applies.</summary>
    /// <param name="certificate">The server certificate.</param>
    /// <param name="chain">The certificate chain.</param>
    /// <param name="errors">The problems found by the system.</param>
    /// <returns><see langword="true"/> when a client with these settings connects.</returns>
    private bool Accepts(X509Certificate certificate, X509Chain chain, SslPolicyErrors errors)
    {
        if (_tls.CertificateValidationHandler is { } handler)
        {
            return handler(new(certificate, chain, errors, channel));
        }

        return (_tls.IgnoreCertificateChainErrors ? errors & ~SslPolicyErrors.RemoteCertificateChainErrors : errors) == SslPolicyErrors.None;
    }

    /// <summary>Creates the handshake options. A WebSocket ignores some of the settings, so they are left out for it.</summary>
    /// <returns>The options.</returns>
    private SslClientAuthenticationOptions CreateOptions()
    {
        var options = new SslClientAuthenticationOptions
        {
            TargetHost = target.TlsHost,
            ClientCertificates = _tls.ClientCertificatesProvider?.GetCertificates(),
            RemoteCertificateValidationCallback = (_, certificate, chain, errors) =>
            {
                _isRefused = !Accepts(certificate!, chain!, errors);
                _report = ServerCertificateReport.Create(
                    (X509Certificate2)certificate!,
                    chain!.ChainStatus,
                    errors,
                    timeProvider.GetUtcNow());
                return !_isRefused;
            },
        };
        if (target.Address is not null)
        {
            return options;
        }

        options.ApplicationProtocols = _tls.ApplicationProtocols;
        options.EnabledSslProtocols = _tls.SslProtocol;
        options.EncryptionPolicy = _tls.EncryptionPolicy;
        options.AllowRenegotiation = _tls.AllowRenegotiation;
        options.CertificateRevocationCheckMode = _tls.IgnoreCertificateRevocationErrors ? X509RevocationMode.NoCheck : _tls.RevocationMode;
        if (_tls.CertificateSelectionHandler is { } select)
        {
            options.LocalCertificateSelectionCallback = (_, host, local, remote, issuers) => select(new(host, local, remote, issuers, (MqttClientTcpOptions)channel));
        }

        if (_tls.TrustChain is { Count: > 0 } trusted)
        {
            options.CertificateChainPolicy = new()
            {
                TrustMode = X509ChainTrustMode.CustomRootTrust,
                VerificationFlags = X509VerificationFlags.IgnoreEndRevocationUnknown,
                RevocationMode = options.CertificateRevocationCheckMode,
            };
            options.CertificateChainPolicy.CustomTrustStore.AddRange(trusted);
        }

        return options;
    }
}
