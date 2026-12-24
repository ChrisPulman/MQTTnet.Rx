// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>A broker on a free IPv4 loopback port that accepts only TLS connections.</summary>
/// <param name="Server">The started server.</param>
/// <param name="Port">The TLS port.</param>
internal sealed record TlsLoopbackBroker(MqttServer Server, int Port) : IDisposable
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Server.Dispose();

    /// <summary>Starts a broker.</summary>
    /// <param name="certificate">The server certificate.</param>
    /// <returns>The running broker.</returns>
    internal static async Task<TlsLoopbackBroker> StartAsync(X509Certificate2 certificate)
    {
        var port = LoopbackBroker.FindPort();
        var server = new MqttServerFactory().CreateMqttServer(new MqttServerOptionsBuilder()
            .WithEncryptedEndpoint()
            .WithEncryptedEndpointPort(port)
            .WithEncryptedEndpointBoundIPAddress(IPAddress.Loopback)
            .WithEncryptedEndpointBoundIPV6Address(IPAddress.None)
            .WithEncryptionCertificate(certificate)
            .Build());
        await server.StartAsync();
        return new(server, port);
    }
}
