// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;

namespace MQTTnet.Rx.Toolkit.Security;

/// <summary>Loads the certificates of a connection and releases them together.</summary>
internal sealed class CertificateSet : IDisposable
{
    /// <summary>Stores the loaded certificates.</summary>
    private readonly List<X509Certificate2> _certificates = [];

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var certificate in _certificates)
        {
            certificate.Dispose();
        }

        _certificates.Clear();
    }

    /// <summary>Loads a PKCS#12 file.</summary>
    /// <param name="path">The file path.</param>
    /// <param name="password">The password, or an empty string.</param>
    /// <returns>The certificate with its private key.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal X509Certificate2Collection LoadPkcs12(string path, string password) =>
        Keep([X509CertificateLoader.LoadPkcs12FromFile(path, password.Length == 0 ? null : password)]);

    /// <summary>Finds certificates in a certificate store.</summary>
    /// <param name="name">The store name.</param>
    /// <param name="location">The store location.</param>
    /// <param name="findType">The search criterion.</param>
    /// <param name="findValue">The entered value. For time criteria, a blank value means the current time.</param>
    /// <param name="validOnly">Whether to return only certificates that are valid on this computer.</param>
    /// <param name="timeProvider">The clock used for a blank time value.</param>
    /// <returns>The matching certificates.</returns>
    internal X509Certificate2Collection LoadFromStore(
        StoreName name,
        StoreLocation location,
        X509FindType findType,
        string findValue,
        bool validOnly,
        TimeProvider timeProvider)
    {
        using var store = new X509Store(name, location);
        store.Open(OpenFlags.ReadOnly);
        return Keep(store.Certificates.Find(findType, ParseFindValue(findType, findValue, timeProvider), validOnly));
    }

    /// <summary>Loads trusted certificates from PEM bundles and DER files.</summary>
    /// <param name="paths">The file paths.</param>
    /// <returns>Every certificate in the files.</returns>
    internal X509Certificate2Collection LoadTrusted(List<string> paths)
    {
        var trusted = new X509Certificate2Collection();
        foreach (var path in paths)
        {
            var certificates = new X509Certificate2Collection();
            certificates.ImportFromPemFile(path);
            if (certificates.Count == 0)
            {
                // The PEM reader finds no certificate in a DER file.
                _ = certificates.Add(X509CertificateLoader.LoadCertificateFromFile(path));
            }

            trusted.AddRange(Keep(certificates));
        }

        return trusted;
    }

    /// <summary>Converts the entered value to the type required by the search criterion.</summary>
    /// <param name="findType">The search criterion.</param>
    /// <param name="findValue">The entered value.</param>
    /// <param name="timeProvider">The clock used for a blank time value.</param>
    /// <returns>A local time for time criteria, or the entered text.</returns>
    private static object ParseFindValue(X509FindType findType, string findValue, TimeProvider timeProvider)
    {
        if (findType is not (X509FindType.FindByTimeValid or X509FindType.FindByTimeNotYetValid or X509FindType.FindByTimeExpired))
        {
            return findValue;
        }

        return string.IsNullOrWhiteSpace(findValue)
            ? timeProvider.GetLocalNow().DateTime
            : DateTime.Parse(findValue, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal);
    }

    /// <summary>Takes ownership of loaded certificates.</summary>
    /// <param name="certificates">The certificates.</param>
    /// <returns>The same certificates.</returns>
    private X509Certificate2Collection Keep(X509Certificate2Collection certificates)
    {
        foreach (var certificate in certificates)
        {
            _certificates.Add(certificate);
        }

        return certificates;
    }
}
