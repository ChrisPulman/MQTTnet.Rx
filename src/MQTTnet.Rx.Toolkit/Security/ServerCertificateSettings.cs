// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;

namespace MQTTnet.Rx.Toolkit.Security;

/// <summary>Stores how a server certificate is validated.</summary>
/// <param name="AllowUntrusted">Whether to accept a certificate from an unknown issuer. Revoked certificates are still refused.</param>
/// <param name="IgnoreChainErrors">Whether to accept every problem of the certificate chain.</param>
/// <param name="IgnoreRevocationErrors">Whether to skip the revocation check.</param>
/// <param name="RevocationMode">The revocation check used for a rebuilt chain.</param>
/// <param name="Trusted">The certificates trusted instead of the system store, or an empty collection.</param>
/// <param name="RebuildChain">Whether the transport ignores the trust and revocation settings, so that the chain must be built again.</param>
internal sealed record ServerCertificateSettings(
    bool AllowUntrusted,
    bool IgnoreChainErrors,
    bool IgnoreRevocationErrors,
    X509RevocationMode RevocationMode,
    X509Certificate2Collection Trusted,
    bool RebuildChain);
