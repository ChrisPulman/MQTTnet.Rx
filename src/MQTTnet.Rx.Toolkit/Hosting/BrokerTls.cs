// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Configures the encrypted endpoint of the embedded broker.</summary>
/// <param name="Port">The TCP port.</param>
/// <param name="CertificatePath">The PKCS#12 file with the server certificate and its private key.</param>
/// <param name="CertificatePassword">The password of the file, or an empty string.</param>
/// <param name="IsRequired">Whether the broker accepts only encrypted connections.</param>
internal sealed record BrokerTls(int Port, string CertificatePath, string CertificatePassword, bool IsRequired)
{
    /// <summary>Describes the endpoint without the password, because this text can appear in a log.</summary>
    /// <returns>The text.</returns>
    public override string ToString() =>
        $"{nameof(BrokerTls)} {{ Port = {Port}, CertificatePath = {CertificatePath}, CertificatePassword = ***, IsRequired = {IsRequired} }}";
}
