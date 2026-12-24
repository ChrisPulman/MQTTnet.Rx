// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Security;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies thumbprints, certificate files, the certificate store and the release of loaded certificates.</summary>
public sealed class CertificateHandlingTests
{
    /// <summary>The purpose used in validation messages.</summary>
    private const string Purpose = "Pinning";

    /// <summary>Checks that thumbprints match in the notations of common tools.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ThumbprintsMatchCommonNotationsAsync()
    {
        using var certificate = TestCertificates.CreateServer(null);
        var sha1 = certificate.GetCertHashString(HashAlgorithmName.SHA1);
        var sha256 = certificate.GetCertHashString(HashAlgorithmName.SHA256);
        string[] notations =
        [
            sha1,
            sha1.ToLowerInvariant(),
            TestCertificates.AddColons(sha256),
            $"\u200E{sha1}",
        ];
        foreach (var notation in notations)
        {
            CertificateThumbprint.ThrowIfInvalid(notation, Purpose);
            await Assert.That(CertificateThumbprint.Matches(certificate, notation)).IsTrue();
        }

        await Assert.That(CertificateThumbprint.Matches(certificate, new('0', sha1.Length))).IsFalse();
        await Assert.That(CertificateThumbprint.Matches(null, sha1)).IsFalse();
    }

    /// <summary>Checks that an incomplete thumbprint is reported before the connection starts.</summary>
    /// <param name="thumbprint">The entered text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("")]
    [Arguments("AB:CD")]
    public async Task IncompleteThumbprintIsReportedAsync(string thumbprint)
    {
        await Assert.That(() => CertificateThumbprint.ThrowIfInvalid(thumbprint, Purpose)).Throws<InvalidOperationException>();
        using var connection = new ConnectionOptionsViewModel { UseTls = true, CertificateValidationMode = CertificateValidationMode.PinnedThumbprint, PinnedServerCertificateThumbprint = thumbprint };
        await Assert.That(connection.BuildConnectRequest).Throws<InvalidOperationException>();
    }

    /// <summary>Checks that every certificate of a PEM bundle and a DER file is trusted, and that paths can contain a comma.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TrustFilesAreLoadedCompletelyAsync()
    {
        using var directory = new TemporaryDirectory();
        using var root = TestCertificates.CreateAuthority("Root CA");
        using var second = TestCertificates.CreateAuthority("Second CA");
        using var third = TestCertificates.CreateAuthority("Third CA");
        var bundle = directory.CreateFilePath("site, north.pem");
        var binary = directory.CreateFilePath("third.cer");
        await File.WriteAllTextAsync(bundle, $"{root.ExportCertificatePem()}\n{second.ExportCertificatePem()}\n");
        await File.WriteAllBytesAsync(binary, third.Export(X509ContentType.Cert));
        using var connection = new ConnectionOptionsViewModel { UseTls = true, TrustChainCertificatePaths = $"{bundle};{binary}" };
        var trusted = connection.BuildClientOptions().ChannelOptions.TlsOptions.TrustChain;
        var names = Array.ConvertAll([.. trusted], static certificate => certificate.Subject);
        await Assert.That(names).IsEquivalentTo(new[] { root.Subject, second.Subject, third.Subject });
    }

    /// <summary>Checks that every offered search type can be used with the text of the editor.</summary>
    /// <param name="findType">The search type.</param>
    /// <param name="value">The entered text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(X509FindType.FindByTimeValid, "")]
    [Arguments(X509FindType.FindByTimeExpired, "2026-01-31 12:00")]
    [Arguments(X509FindType.FindByTimeNotYetValid, "2026-01-31")]
    [Arguments(X509FindType.FindBySubjectName, "mqtt-toolkit-no-such-certificate")]
    public async Task StoreSearchAcceptsEditorTextAsync(X509FindType findType, string value)
    {
        using var certificates = new CertificateSet();
        var found = certificates.LoadFromStore(StoreName.My, StoreLocation.CurrentUser, findType, value, false, TimeProvider.System);
        foreach (var certificate in found)
        {
            await Assert.That(certificate.Subject.Contains("mqtt-toolkit", StringComparison.Ordinal)).IsFalse();
        }
    }

    /// <summary>Checks that a request releases its certificates, and that a failed build releases them too.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RequestOwnsItsCertificatesAsync()
    {
        using var directory = new TemporaryDirectory();
        using var client = TestCertificates.CreateServer(null);
        var path = directory.CreateFilePath("client.pfx");
        await File.WriteAllBytesAsync(path, client.Export(X509ContentType.Pkcs12));
        using var connection = new ConnectionOptionsViewModel { UseTls = true, ClientCertificateSource = ClientCertificateSource.File, ClientCertificatePath = path };
        var request = connection.BuildConnectRequest();
        var offered = request.Options.ChannelOptions.TlsOptions.ClientCertificatesProvider.GetCertificates()[0];
        await Assert.That(offered.Handle).IsNotEqualTo(nint.Zero);
        await Assert.That(request.ReconnectPolicy).IsNotNull();
        request.Resources!.Dispose();
        await Assert.That(offered.Handle).IsEqualTo(nint.Zero);

        connection.ReconnectAutomatically = false;
        using var manual = connection.BuildConnectRequest().Resources;
        await Assert.That(connection.BuildConnectRequest().ReconnectPolicy).IsNull();
        connection.TlsOptionsConfigurator = static _ => throw new InvalidOperationException("configuration failed");
        await Assert.That(connection.BuildConnectRequest).Throws<InvalidOperationException>();
    }

    /// <summary>Checks that a WebSocket offers only the selected certificate, because it has no selection callback.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task WebSocketOffersSelectedCertificateAsync()
    {
        using var first = TestCertificates.CreateServer(null);
        using var second = TestCertificates.CreateServer(null);
        using var connection = new ConnectionOptionsViewModel
        {
            TransportMode = MqttTransportMode.WebSocket,
            UseTls = true,
            ClientCertificateSource = ClientCertificateSource.Provider,
            ClientCertificateProvider = () => [first, second],
        };
        await Assert.That(GetOffered(connection)).IsEquivalentTo(new[] { first.Thumbprint, second.Thumbprint });
        connection.CertificateSelectionMode = CertificateSelectionMode.First;
        await Assert.That(GetOffered(connection)).IsEquivalentTo(new[] { first.Thumbprint });
        connection.CertificateSelectionMode = CertificateSelectionMode.Thumbprint;
        connection.SelectedClientCertificateThumbprint = second.Thumbprint;
        await Assert.That(GetOffered(connection)).IsEquivalentTo(new[] { second.Thumbprint });
    }

    /// <summary>Gets the thumbprints of the offered client certificates.</summary>
    /// <param name="connection">The edited options.</param>
    /// <returns>The thumbprints.</returns>
    private static List<string> GetOffered(ConnectionOptionsViewModel connection)
    {
        var tls = connection.BuildClientOptions().ChannelOptions.TlsOptions;
        List<string> thumbprints = [];
        foreach (var certificate in tls.ClientCertificatesProvider.GetCertificates())
        {
            thumbprints.Add(certificate.GetCertHashString());
        }

        return thumbprints;
    }
}
