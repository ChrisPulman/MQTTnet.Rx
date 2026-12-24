// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net.Security;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Describes a server certificate and the problems found in it.</summary>
/// <param name="Description">The subject, the issuer, the validity, the names and the thumbprint.</param>
/// <param name="Problems">The problems reported by the system, or an empty string.</param>
/// <param name="Hint">What the user can do about the problems, or an empty string.</param>
/// <param name="IsExpiring">Whether the certificate has expired or expires soon.</param>
internal sealed record ServerCertificateReport(string Description, string Problems, string Hint, bool IsExpiring)
{
    /// <summary>The remaining validity in days from which the report warns.</summary>
    private const int ExpiryWarningDays = 30;

    /// <summary>The identifier of the certificate extension that contains the host names.</summary>
    private const string AlternativeNames = "2.5.29.17";

    /// <summary>Creates a report during the TLS handshake.</summary>
    /// <param name="certificate">The server certificate.</param>
    /// <param name="chainProblems">The problems of the certificate chain.</param>
    /// <param name="errors">The problems found by the system.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The report.</returns>
    internal static ServerCertificateReport Create(X509Certificate2 certificate, X509ChainStatus[] chainProblems, SslPolicyErrors errors, DateTimeOffset now)
    {
        var days = (int)(certificate.NotAfter.ToUniversalTime() - now.UtcDateTime).TotalDays;
        var names = GetNames(certificate);
        var description = string.Create(
            CultureInfo.InvariantCulture,
            $"Certificate {certificate.Subject}, issued by {certificate.Issuer}, valid until {certificate.NotAfter:yyyy-MM-dd} ({days} days left). ")
            + $"Names: {names}. SHA-256: {certificate.GetCertHashString(HashAlgorithmName.SHA256)}.";
        List<string> problems = [];
        List<string> hints = [];
        if ((errors & SslPolicyErrors.RemoteCertificateNameMismatch) != SslPolicyErrors.None)
        {
            problems.Add("The certificate was issued for another name.");
            hints.Add($"Connect with a name of the certificate, or enter one as TLS target host: {names}.");
        }

        foreach (var status in chainProblems)
        {
            problems.Add($"{status.Status}: {status.StatusInformation.Trim()}");
            var hint = GetHint(status.Status);
            if (!hints.Contains(hint))
            {
                hints.Add(hint);
            }
        }

        return new(description, string.Join(' ', problems), string.Join(' ', hints), days < ExpiryWarningDays);
    }

    /// <summary>Creates the result for a certificate that the settings refuse.</summary>
    /// <returns>The result of the TLS step.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal DiagnosticResult Refuse() => DiagnosticResult.Failed(
        $"The settings refuse the certificate. {Problems} {Description}",
        Hint.Length == 0 ? "Check the server certificate validation and the pinned thumbprint." : Hint);

    /// <summary>Creates the result for a certificate that the settings accept.</summary>
    /// <param name="connection">The TLS version and the cipher suite.</param>
    /// <param name="checksTrust">Whether the settings check the issuer or the thumbprint, so that a problem reported by the system does not matter.</param>
    /// <returns>The result of the TLS step.</returns>
    internal DiagnosticResult Accept(string connection, bool checksTrust)
    {
        var detail = $"{connection}. {Description}";
        if (Problems.Length != 0 && !checksTrust)
        {
            return DiagnosticResult.Warning($"The settings accept the certificate, but it has a problem. {Problems} {detail}", Hint);
        }

        return IsExpiring ? DiagnosticResult.Warning(detail, "The certificate has expired or expires soon. Renew it.") : DiagnosticResult.Passed(detail);
    }

    /// <summary>Finds a hint for a problem of the certificate chain.</summary>
    /// <param name="status">The problem.</param>
    /// <returns>The hint.</returns>
    private static string GetHint(X509ChainStatusFlags status) => status switch
    {
        X509ChainStatusFlags.UntrustedRoot or X509ChainStatusFlags.PartialChain =>
            "This computer does not know the issuer. Add the issuer's certificate file to the custom trust-chain certificates, or pin the SHA-256 thumbprint.",
        X509ChainStatusFlags.NotTimeValid => "The certificate has expired or is not valid yet. Renew it, and check the clocks of both computers.",
        X509ChainStatusFlags.RevocationStatusUnknown or X509ChainStatusFlags.OfflineRevocation =>
            "The revocation server of the issuer cannot be reached. Ignore revocation errors if this computer has no internet access.",
        X509ChainStatusFlags.Revoked => "The issuer has withdrawn the certificate. Replace it.",
        _ => "Check the certificate of the broker.",
    };

    /// <summary>Reads the names for which a certificate is valid.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The names separated by commas.</returns>
    private static string GetNames(X509Certificate2 certificate)
    {
        List<string> names = [];
        if (certificate.Extensions[AlternativeNames] is X509SubjectAlternativeNameExtension extension)
        {
            names.AddRange(extension.EnumerateDnsNames());
            foreach (var address in extension.EnumerateIPAddresses())
            {
                names.Add(address.ToString());
            }
        }

        return names.Count == 0 ? "none" : string.Join(", ", names);
    }
}
