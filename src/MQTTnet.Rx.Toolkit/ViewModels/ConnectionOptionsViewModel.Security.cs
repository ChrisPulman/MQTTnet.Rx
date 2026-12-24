// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Security;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Maps the TLS and certificate settings.</summary>
internal sealed partial class ConnectionOptionsViewModel
{
    /// <summary>Configures the TLS application protocols.</summary>
    /// <param name="options">The TLS options builder.</param>
    private void AddApplicationProtocols(MqttClientTlsOptionsBuilder options)
    {
        var protocols = new List<SslApplicationProtocol>();
        foreach (var protocol in MqttOptionTextParser.SplitList(TlsApplicationProtocols))
        {
            protocols.Add(new(protocol));
        }

        if (protocols.Count > 0)
        {
            _ = options.WithApplicationProtocols(protocols);
        }
    }

    /// <summary>Applies the selected client certificate before connecting, because a WebSocket cannot use a selection handler.</summary>
    /// <param name="certificates">The available certificates.</param>
    /// <returns>The certificates offered to the broker.</returns>
    private X509CertificateCollection ChooseClientCertificates(X509CertificateCollection certificates) => CertificateSelectionMode switch
    {
        _ when !UsesWebSocket => certificates,
        CertificateSelectionMode.First => [ConnectionOptionHelpers.SelectFirstCertificate(certificates)],
        CertificateSelectionMode.Thumbprint => [SelectCertificateByThumbprint(certificates)],
        _ => certificates,
    };

    /// <summary>Configures the choice of a client certificate.</summary>
    /// <param name="options">The TLS options builder.</param>
    /// <exception cref="InvalidOperationException">The selected mode needs a valid thumbprint.</exception>
    private void ConfigureCertificateSelection(MqttClientTlsOptionsBuilder options)
    {
        if (CertificateSelectionMode == CertificateSelectionMode.Thumbprint)
        {
            CertificateThumbprint.ThrowIfInvalid(SelectedClientCertificateThumbprint, "Client certificate thumbprint selection");
        }

        var handler = CertificateSelectionMode switch
        {
            CertificateSelectionMode.Callback => CertificateSelectionHandler,
            CertificateSelectionMode.First when !UsesWebSocket => static args => ConnectionOptionHelpers.SelectFirstCertificate(args.LocalCertificates),
            CertificateSelectionMode.Thumbprint when !UsesWebSocket => args => SelectCertificateByThumbprint(args.LocalCertificates),
            _ => null,
        };
        if (handler is not null)
        {
            _ = options.WithCertificateSelectionHandler(handler);
        }
    }

    /// <summary>Configures how the server certificate is validated.</summary>
    /// <param name="options">The TLS options builder.</param>
    /// <param name="trusted">The certificates trusted instead of the system store.</param>
    /// <exception cref="InvalidOperationException">The selected mode needs a valid thumbprint.</exception>
    private void ConfigureCertificateValidation(MqttClientTlsOptionsBuilder options, X509Certificate2Collection trusted)
    {
        if (CertificateValidationMode == CertificateValidationMode.PinnedThumbprint)
        {
            CertificateThumbprint.ThrowIfInvalid(PinnedServerCertificateThumbprint, "Pinned server certificate validation");
        }

        var handler = CertificateValidationMode switch
        {
            CertificateValidationMode.AllowAll => static _ => true,
            CertificateValidationMode.RejectAll => static _ => false,
            CertificateValidationMode.PinnedThumbprint => args => CertificateThumbprint.Matches(args.Certificate, PinnedServerCertificateThumbprint),
            CertificateValidationMode.Callback => CertificateValidationHandler,
            _ => CreateSystemValidation(trusted),
        };
        if (handler is not null)
        {
            _ = options.WithCertificateValidationHandler(handler);
        }
    }

    /// <summary>Configures the client certificates.</summary>
    /// <param name="options">The TLS options builder.</param>
    /// <param name="certificates">Receives the loaded certificates.</param>
    private void ConfigureClientCertificates(MqttClientTlsOptionsBuilder options, CertificateSet certificates)
    {
        if (ClientCertificateSource == ClientCertificateSource.Provider && ClientCertificateProvider is { } provider)
        {
            _ = options.WithClientCertificatesProvider(new DelegateMqttClientCertificatesProvider(() => ChooseClientCertificates(provider())));
            return;
        }

        var available = ClientCertificateSource switch
        {
            ClientCertificateSource.File when !string.IsNullOrWhiteSpace(ClientCertificatePath) =>
                certificates.LoadPkcs12(ClientCertificatePath, ClientCertificatePassword),
            ClientCertificateSource.Store => certificates.LoadFromStore(
                ClientCertificateStoreName,
                ClientCertificateStoreLocation,
                ClientCertificateFindType,
                ClientCertificateFindValue,
                !ClientCertificateAllowInvalid,
                _timeProvider),
            _ => [],
        };
        if (available.Count == 0)
        {
            return;
        }

        var offered = ChooseClientCertificates(available);
        _ = options.WithClientCertificatesProvider(new DelegateMqttClientCertificatesProvider(() => offered));
    }

    /// <summary>Configures TLS.</summary>
    /// <param name="builder">The client options builder.</param>
    /// <param name="certificates">Receives the loaded certificates.</param>
    private void ConfigureTls(MqttClientOptionsBuilder builder, CertificateSet certificates)
    {
        if (!UseTls)
        {
            return;
        }

        _ = builder.WithTlsOptions(options =>
        {
            _ = options
                .UseTls()
                .WithSslProtocols(SslProtocols)
                .WithAllowUntrustedCertificates(AllowUntrustedCertificates)
                .WithIgnoreCertificateChainErrors(IgnoreCertificateChainErrors)
                .WithIgnoreCertificateRevocationErrors(IgnoreCertificateRevocationErrors)
                .WithAllowRenegotiation(AllowTlsRenegotiation)
                .WithRevocationMode(RevocationMode)
                .WithCipherSuitesPolicy(EncryptionPolicy);

            AddApplicationProtocols(options);
            var trusted = certificates.LoadTrusted(MqttOptionTextParser.SplitEntries(TrustChainCertificatePaths));
            if (trusted.Count > 0)
            {
                _ = options.WithTrustChain(trusted);
            }

            ConfigureCertificateValidation(options, trusted);
            ConfigureCertificateSelection(options);
            ConfigureClientCertificates(options, certificates);
            TlsOptionsConfigurator?.Invoke(options);

            if (!string.IsNullOrWhiteSpace(TlsTargetHost))
            {
                _ = options.WithTargetHost(TlsTargetHost);
            }
        });
    }

    /// <summary>Creates the handler for the certificate settings that MQTTnet does not apply itself.</summary>
    /// <param name="trusted">The certificates trusted instead of the system store.</param>
    /// <returns>The handler, or null when MQTTnet applies every setting.</returns>
    private Func<MqttClientCertificateValidationEventArgs, bool>? CreateSystemValidation(X509Certificate2Collection trusted)
    {
        // MQTTnet applies the trust chain and the revocation settings to TCP only, and it never applies AllowUntrustedCertificates.
        return UsesWebSocket || AllowUntrustedCertificates
            ? new ServerCertificateValidator(new(
                AllowUntrustedCertificates,
                IgnoreCertificateChainErrors,
                IgnoreCertificateRevocationErrors,
                RevocationMode,
                trusted,
                UsesWebSocket)).Validate
            : null;
    }

    /// <summary>Selects the client certificate with the entered thumbprint.</summary>
    /// <param name="certificates">The available certificates.</param>
    /// <returns>The selected certificate.</returns>
    /// <exception cref="InvalidOperationException">No certificate has the thumbprint.</exception>
    private X509Certificate SelectCertificateByThumbprint(X509CertificateCollection certificates)
    {
        foreach (var certificate in certificates)
        {
            if (CertificateThumbprint.Matches(certificate, SelectedClientCertificateThumbprint))
            {
                return certificate;
            }
        }

        throw new InvalidOperationException("No local client certificate matched the selected thumbprint.");
    }
}
