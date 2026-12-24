// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Formats.Asn1;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;

namespace MQTTnet.Rx.Engineering;

/// <summary>Checks the Authenticode signature of one DLL or EXE file.</summary>
internal static class AuthenticodeImage
{
    /// <summary>Stores the object identifier of the content that an Authenticode signature signs.</summary>
    private const string IndirectDataContent = "1.3.6.1.4.1.311.2.1.4";

    /// <summary>Stores the object identifier of the attribute that holds an RFC 3161 timestamp.</summary>
    private const string TimestampAttribute = "1.3.6.1.4.1.311.3.3.1";

    /// <summary>Stores the offset of the checksum in the optional header.</summary>
    private const int ChecksumOffset = 64;

    /// <summary>Stores the offset of the certificate table entry in a 32-bit optional header.</summary>
    private const int CertificateEntryOffset32 = 128;

    /// <summary>Stores the offset of the certificate table entry in a 64-bit optional header.</summary>
    private const int CertificateEntryOffset64 = 144;

    /// <summary>Stores the length of the header that precedes a signature in the certificate table.</summary>
    private const int CertificateHeaderLength = 8;

    /// <summary>Stores the alignment of the certificate table, up to which zeros follow a signature.</summary>
    private const int CertificateAlignment = 8;

    /// <summary>Stores the second half of that header: revision 2.0 and the type for PKCS #7 signatures.</summary>
    private const int CertificateKind = 0x0002_0200;

    /// <summary>Checks that a file has a signature of the expected certificate and was not changed afterwards.</summary>
    /// <param name="image">The content of the file.</param>
    /// <param name="fingerprint">The SHA-256 fingerprint of the certificate.</param>
    /// <param name="requireTimestamp">Whether the signature needs a valid timestamp.</param>
    /// <exception cref="ScriptException">Thrown when the signature is missing or does not have the expected properties.</exception>
    /// <exception cref="CryptographicException">Thrown when the signature is damaged.</exception>
    /// <exception cref="BadImageFormatException">Thrown when the file is not a DLL or EXE file.</exception>
    /// <exception cref="AsnContentException">Thrown when the signed content is damaged.</exception>
    internal static void Verify(byte[] image, string fingerprint, bool requireTimestamp)
    {
        using var reader = new PEReader(new MemoryStream(image));
        var header = reader.PEHeaders.PEHeader ?? throw new ScriptException("The file is not a DLL or EXE file.");
        var table = header.CertificateTableDirectory;
        if (table.Size == 0)
        {
            throw new ScriptException("The file is not signed.");
        }

        if (table.Size < 0 || table.RelativeVirtualAddress < header.SizeOfHeaders || table.RelativeVirtualAddress != image.Length - table.Size)
        {
            throw new ScriptException("The signature is not at the end of the file.");
        }

        var signature = ReadSignature(image.AsSpan(table.RelativeVirtualAddress));
        VerifyContent(image.AsSpan(0, table.RelativeVirtualAddress), reader.PEHeaders, signature.ContentInfo);
        VerifySigner(signature.SignerInfos, fingerprint, requireTimestamp);
    }

    /// <summary>Reads the signature and checks it with the certificate that it contains.</summary>
    /// <param name="certificateTable">The certificate table of the file.</param>
    /// <returns>The signature.</returns>
    /// <exception cref="ScriptException">Thrown when the table does not contain an Authenticode signature.</exception>
    private static SignedCms ReadSignature(ReadOnlySpan<byte> certificateTable)
    {
        // The hash does not cover this table, so it must contain exactly one signature and nothing else.
        if (certificateTable.Length <= CertificateHeaderLength
            || BinaryPrimitives.ReadInt32LittleEndian(certificateTable) != certificateTable.Length
            || BinaryPrimitives.ReadInt32LittleEndian(certificateTable[sizeof(int)..]) != CertificateKind)
        {
            throw new ScriptException("The file does not have exactly one Authenticode signature.");
        }

        var content = certificateTable[CertificateHeaderLength..];
        _ = AsnDecoder.ReadEncodedValue(content, AsnEncodingRules.BER, out _, out _, out var length);
        var padding = content[length..];
        if (padding.Length >= CertificateAlignment || padding.ContainsAnyExcept((byte)0))
        {
            throw new ScriptException("The file has data after its signature.");
        }

        var signature = new SignedCms();
        signature.Decode(content[..length]);
        signature.CheckSignature(verifySignatureOnly: true);
        return signature.ContentInfo.ContentType.Value == IndirectDataContent
            ? signature
            : throw new ScriptException("The signature is not an Authenticode signature.");
    }

    /// <summary>Compares the signed hash with the hash of the file.</summary>
    /// <param name="image">The content of the file before the signature.</param>
    /// <param name="headers">The headers of the file.</param>
    /// <param name="content">The signed content, which is the kind of the file and its hash with the algorithm.</param>
    /// <exception cref="ScriptException">Thrown when the hashes differ.</exception>
    private static void VerifyContent(ReadOnlySpan<byte> image, PEHeaders headers, ContentInfo content)
    {
        var data = new AsnReader(content.Content, AsnEncodingRules.DER).ReadSequence();
        _ = data.ReadEncodedValue();
        var digest = data.ReadSequence();
        var algorithm = Oid.FromOidValue(digest.ReadSequence().ReadObjectIdentifier(), OidGroup.HashAlgorithm).FriendlyName!;

        // The hash leaves out the checksum and the location of the signature, because signing changes them.
        var checksum = headers.PEHeaderStartOffset + ChecksumOffset;
        var entry = headers.PEHeaderStartOffset
            + (headers.PEHeader!.Magic == PEMagic.PE32Plus ? CertificateEntryOffset64 : CertificateEntryOffset32);
        using var hash = IncrementalHash.CreateHash(new(algorithm.ToUpperInvariant()));
        hash.AppendData(image[..checksum]);
        hash.AppendData(image[(checksum + sizeof(uint))..entry]);
        hash.AppendData(image[(entry + sizeof(ulong))..]);
        if (!hash.GetHashAndReset().AsSpan().SequenceEqual(digest.ReadOctetString()))
        {
            throw new ScriptException("The file was changed after it was signed.");
        }
    }

    /// <summary>Checks the certificate and the timestamp of the signature.</summary>
    /// <param name="signers">The signers.</param>
    /// <param name="fingerprint">The SHA-256 fingerprint of the certificate.</param>
    /// <param name="requireTimestamp">Whether the signature needs a valid timestamp.</param>
    /// <exception cref="ScriptException">Thrown when the certificate is another one or the timestamp is missing.</exception>
    private static void VerifySigner(SignerInfoCollection signers, string fingerprint, bool requireTimestamp)
    {
        var signer = signers.Count == 1 ? signers[0] : throw new ScriptException($"The signature has {signers.Count} signers instead of one.");
        var actual = signer.Certificate?.GetCertHashString(HashAlgorithmName.SHA256);
        if (!string.Equals(actual, fingerprint, StringComparison.OrdinalIgnoreCase))
        {
            throw new ScriptException($"The file is signed by another certificate ({actual}).");
        }

        if (requireTimestamp && !HasTimestamp(signer))
        {
            throw new ScriptException("The signature has no valid timestamp.");
        }
    }

    /// <summary>Checks whether a timestamp from the validity period of the certificate was added to the signature.</summary>
    /// <param name="signer">The signer.</param>
    /// <returns><see langword="true"/> when a timestamp belongs to the signature.</returns>
    private static bool HasTimestamp(SignerInfo signer)
    {
        foreach (var attribute in signer.UnsignedAttributes)
        {
            if (attribute.Oid.Value == TimestampAttribute
                && attribute.Values is [var value]
                && Rfc3161TimestampToken.TryDecode(value.RawData, out var token, out _)
                && token.VerifySignatureForSignerInfo(signer, out _)
                && token.TokenInfo.Timestamp >= signer.Certificate!.NotBefore
                && token.TokenInfo.Timestamp <= signer.Certificate.NotAfter)
            {
                return true;
            }
        }

        return false;
    }
}
