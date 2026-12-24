// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Creates certificates for tests.</summary>
internal static class TestCertificates
{
    /// <summary>The object identifier of server authentication.</summary>
    private const string ServerAuthentication = "1.3.6.1.5.5.7.3.1";

    /// <summary>The number of days for which a certificate is valid.</summary>
    private const int ValidDays = 30;

    /// <summary>Separates the bytes of a thumbprint with colons, as common tools print it.</summary>
    /// <param name="thumbprint">The hexadecimal digits.</param>
    /// <returns>The separated digits.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string AddColons(string thumbprint) => BitConverter.ToString(Convert.FromHexString(thumbprint)).Replace('-', ':');

    /// <summary>Creates a certificate authority.</summary>
    /// <param name="name">The common name.</param>
    /// <returns>The certificate with its private key.</returns>
    internal static X509Certificate2 CreateAuthority(string name)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        var now = TimeProvider.System.GetUtcNow();
        return Reload(request.CreateSelfSigned(now.AddDays(-ValidDays), now.AddDays(ValidDays)));
    }

    /// <summary>Creates a server certificate for localhost.</summary>
    /// <param name="authority">The issuer, or null for a self-signed certificate.</param>
    /// <returns>The certificate with its private key.</returns>
    internal static X509Certificate2 CreateServer(X509Certificate2? authority)
    {
        const int serialLength = 8;
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new(ServerAuthentication)], false));
        var now = TimeProvider.System.GetUtcNow();
        if (authority is null)
        {
            return Reload(request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1)));
        }

        using var certificate = request.Create(authority, now.AddDays(-1), now.AddDays(1), RandomNumberGenerator.GetBytes(serialLength));
        return Reload(certificate.CopyWithPrivateKey(key));
    }

    /// <summary>Stores the key with the certificate, as a TLS server needs it on Windows.</summary>
    /// <param name="certificate">The certificate with a temporary key.</param>
    /// <returns>The certificate with a stored key.</returns>
    private static X509Certificate2 Reload(X509Certificate2 certificate)
    {
        using (certificate)
        {
            return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pkcs12), null, X509KeyStorageFlags.Exportable);
        }
    }
}
