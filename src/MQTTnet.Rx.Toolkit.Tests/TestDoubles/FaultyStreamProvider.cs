// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Channel;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Connects over TCP and fails writes on request.</summary>
internal sealed class FaultyStreamProvider : IMqttClientStreamProvider
{
    /// <summary>Tracks whether writes fail.</summary>
    private volatile bool _failWrites;

    /// <inheritdoc/>
    public async Task<Stream> ConnectAsync(EndPoint brokerEndPoint, CancellationToken cancellationToken)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(brokerEndPoint, cancellationToken);
        return new FaultyStream(this, socket);
    }

    /// <summary>Makes every later write fail.</summary>
    internal void FailWrites() => _failWrites = true;

    /// <summary>A network stream with an artificial fault.</summary>
    /// <param name="owner">The provider that controls the fault.</param>
    /// <param name="socket">The connected socket.</param>
    private sealed class FaultyStream(FaultyStreamProvider owner, Socket socket) : NetworkStream(socket, true)
    {
        /// <inheritdoc/>
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            owner._failWrites ? throw new IOException("Broken pipe") : base.WriteAsync(buffer, offset, count, cancellationToken);

        /// <inheritdoc/>
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            owner._failWrites ? throw new IOException("Broken pipe") : base.WriteAsync(buffer, cancellationToken);
    }
}
