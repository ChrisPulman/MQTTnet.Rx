// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Creates self-signed certificates that exist only in memory.</summary>
internal static class TestCertificate
{
    /// <summary>The number of days that a certificate is valid before and after now.</summary>
    private const int ValidDays = 1;

    /// <summary>Creates a self-signed certificate with its private key.</summary>
    /// <param name="name">The common name.</param>
    /// <returns>The certificate.</returns>
    internal static X509Certificate2 Create(string name)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        var now = TimeProvider.System.GetUtcNow();
        using var certificate = request.CreateSelfSigned(now.AddDays(-ValidDays), now.AddDays(ValidDays));

        // Windows needs a key that was imported, because its TLS implementation cannot use an ephemeral key.
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }
}
