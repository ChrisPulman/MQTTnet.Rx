// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Gets the client certificates from a callback for each connection.</summary>
/// <param name="provider">Gets the certificates.</param>
internal sealed class DelegateMqttClientCertificatesProvider(Func<X509CertificateCollection> provider) : IMqttClientCertificatesProvider
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public X509CertificateCollection GetCertificates() => provider();
}
