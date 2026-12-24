// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.Versioning;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using MQTTnet.Server;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the transport configuration of the server-options builder.</summary>
public sealed class ServerTransportOptionsTests
{
    /// <summary>The initial buffer size.</summary>
    private const int InitialSize = 1_024;

    /// <summary>The maximum buffer size.</summary>
    private const int MaximumSize = 2_048;

    /// <summary>Verifies that every setting reaches both endpoints.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task TransportSettings_ReachOptionsAsync()
    {
        var builder = new MqttServerOptionsBuilder();
        var linger = new LingerOption(true, 1);
        var interval = TimeSpan.FromMilliseconds(InitialSize);

        var result = builder
            .WithKeepAliveMonitorInterval(interval)
            .WithWriterBuffer(InitialSize, MaximumSize)
            .WithNoDelay(false)
            .WithLinger(linger);
        var options = result.Build();

        await Assert.That(result).IsSameReferenceAs(builder);
        await Assert.That(options.KeepAliveOptions.MonitorInterval).IsEqualTo(interval);
        await Assert.That(options.WriterBufferSize).IsEqualTo(InitialSize);
        await Assert.That(options.WriterBufferSizeMax).IsEqualTo(MaximumSize);
        await Assert.That(options.DefaultEndpointOptions.NoDelay).IsFalse();
        await Assert.That(options.TlsEndpointOptions.NoDelay).IsFalse();
        await Assert.That(options.DefaultEndpointOptions.LingerState).IsSameReferenceAs(linger);
        await Assert.That(options.TlsEndpointOptions.LingerState).IsSameReferenceAs(linger);
    }

    /// <summary>Verifies that impossible settings are rejected.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task TransportSettings_RejectImpossibleValuesAsync()
    {
        var builder = new MqttServerOptionsBuilder();

        await Assert.That(() => builder.WithKeepAliveMonitorInterval(TimeSpan.Zero)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => builder.WithWriterBuffer(0, MaximumSize)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => builder.WithWriterBuffer(InitialSize, 1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => builder.WithLinger(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Verifies that the encrypted endpoint uses the allowed cipher suites, or that the caller learns that Windows cannot restrict them.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [UnsupportedOSPlatform("windows")]
    [UnsupportedOSPlatform("android")]
    public async Task WithCipherSuites_SetsPolicyOrReportsPlatformAsync()
    {
        const TlsCipherSuite suite = TlsCipherSuite.TLS_AES_256_GCM_SHA384;
        var builder = new MqttServerOptionsBuilder();

        await Assert.That(() => builder.WithCipherSuites(null!)).ThrowsExactly<ArgumentNullException>();
        await Assert.That(() => builder.WithCipherSuites()).ThrowsExactly<ArgumentException>();
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            await Assert.That(() => builder.WithCipherSuites(suite)).ThrowsExactly<PlatformNotSupportedException>();
            return;
        }

        var options = builder.WithCipherSuites(suite).Build();
        await Assert.That(options.TlsEndpointOptions.CipherSuitesPolicy!.AllowedCipherSuites).IsEquivalentTo([suite]);
    }
}
