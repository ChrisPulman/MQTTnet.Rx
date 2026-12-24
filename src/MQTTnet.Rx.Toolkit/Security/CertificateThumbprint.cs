// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace MQTTnet.Rx.Toolkit.Security;

/// <summary>Compares certificates with thumbprints entered by the user.</summary>
internal static class CertificateThumbprint
{
    /// <summary>The number of hexadecimal digits in a SHA-1 thumbprint.</summary>
    private const int Sha1Length = 40;

    /// <summary>The number of hexadecimal digits in a SHA-256 thumbprint.</summary>
    private const int Sha256Length = 64;

    /// <summary>Rejects text that is not a thumbprint.</summary>
    /// <param name="thumbprint">The entered text.</param>
    /// <param name="purpose">The setting that needs the thumbprint.</param>
    /// <exception cref="InvalidOperationException">The text does not contain a SHA-1 or SHA-256 thumbprint.</exception>
    internal static void ThrowIfInvalid(string thumbprint, string purpose)
    {
        if (string.IsNullOrWhiteSpace(thumbprint))
        {
            throw new InvalidOperationException($"{purpose} requires a thumbprint.");
        }

        if (Normalize(thumbprint).Length is not (Sha1Length or Sha256Length))
        {
            throw new InvalidOperationException($"{purpose} requires a thumbprint with {Sha1Length} (SHA-1) or {Sha256Length} (SHA-256) hexadecimal digits.");
        }
    }

    /// <summary>Compares a certificate with a SHA-1 or SHA-256 thumbprint.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="thumbprint">The entered text. Spaces, colons and letter case are ignored.</param>
    /// <returns><see langword="true"/> when the thumbprint identifies the certificate.</returns>
    internal static bool Matches(X509Certificate? certificate, string thumbprint)
    {
        if (certificate is null)
        {
            return false;
        }

        var expected = Normalize(thumbprint);
        var algorithm = expected.Length == Sha256Length ? HashAlgorithmName.SHA256 : HashAlgorithmName.SHA1;
        var actual = Encoding.ASCII.GetBytes(certificate.GetCertHashString(algorithm));
        return CryptographicOperations.FixedTimeEquals(actual, Encoding.ASCII.GetBytes(expected.ToUpperInvariant()));
    }

    /// <summary>Keeps the hexadecimal digits of the entered text.</summary>
    /// <param name="thumbprint">The entered text.</param>
    /// <returns>The hexadecimal digits.</returns>
    private static string Normalize(string thumbprint)
    {
        var digits = new char[thumbprint.Length];
        var count = 0;
        foreach (var character in thumbprint)
        {
            if (!char.IsAsciiHexDigit(character))
            {
                continue;
            }

            digits[count] = character;
            count++;
        }

        return new(digits, 0, count);
    }
}
