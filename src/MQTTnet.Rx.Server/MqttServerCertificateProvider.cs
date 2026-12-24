// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Certificates;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Provides a TLS server certificate that can be replaced while the broker runs.</summary>
/// <remarks>
/// Pass an instance to <c>WithEncryptionCertificate</c> and subscribe <see cref="Update"/> to a sequence of renewed
/// certificates. The broker reads the certificate for every new connection, and open connections keep theirs. The caller
/// owns the certificates, must not dispose the current one, and must keep a replaced one until the TLS handshakes that began
/// with it have ended.
/// </remarks>
[System.Diagnostics.DebuggerDisplay("MqttServerCertificateProvider: {_certificate.Thumbprint}")]
public sealed class MqttServerCertificateProvider : ICertificateProvider
{
    /// <summary>The certificate of new connections.</summary>
    private X509Certificate2 _certificate;

    /// <summary>Initializes a new instance of the <see cref="MqttServerCertificateProvider"/> class.</summary>
    /// <param name="certificate">The first certificate, including its private key.</param>
    /// <exception cref="ArgumentException"><paramref name="certificate"/> has no private key.</exception>
    public MqttServerCertificateProvider(X509Certificate2 certificate) => _certificate = RequirePrivateKey(certificate);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public X509Certificate2 GetCertificate() => Volatile.Read(ref _certificate);

    /// <summary>Replaces the certificate of new connections.</summary>
    /// <param name="certificate">The new certificate, including its private key.</param>
    /// <exception cref="ArgumentException"><paramref name="certificate"/> has no private key.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Update(X509Certificate2 certificate) => Volatile.Write(ref _certificate, RequirePrivateKey(certificate));

    /// <summary>Requires a certificate that can authenticate the broker.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The checked certificate.</returns>
    /// <exception cref="ArgumentException"><paramref name="certificate"/> has no private key.</exception>
    private static X509Certificate2 RequirePrivateKey(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        return certificate.HasPrivateKey
            ? certificate
            : throw new ArgumentException("The certificate must contain its private key.", nameof(certificate));
    }
}
