// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Channel;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Opens TCP streams that can fail like a broken network connection.</summary>
internal sealed class FaultyStreamProvider : IMqttClientStreamProvider
{
    /// <summary>The message of every artificial fault.</summary>
    internal const string FaultMessage = "Broken pipe";

    /// <summary>Fails the pending read when the connection breaks.</summary>
    private readonly TaskCompletionSource<int> _broken = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Tracks whether writes fail.</summary>
    private volatile bool _failWrites;

    /// <inheritdoc/>
    public async Task<Stream> ConnectAsync(EndPoint brokerEndPoint, CancellationToken cancellationToken)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(brokerEndPoint, cancellationToken);
        return new FaultyStream(this, socket);
    }

    /// <summary>Makes the pending read and every later write fail.</summary>
    internal void Break()
    {
        FailWrites();
        _ = _broken.TrySetException(new IOException(FaultMessage));
    }

    /// <summary>Makes every later write fail.</summary>
    internal void FailWrites() => _failWrites = true;

    /// <summary>A network stream with an artificial fault.</summary>
    /// <param name="owner">The provider that controls the fault.</param>
    /// <param name="socket">The connected socket.</param>
    private sealed class FaultyStream(FaultyStreamProvider owner, Socket socket) : NetworkStream(socket, true)
    {
        /// <inheritdoc/>
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        /// <inheritdoc/>
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = base.ReadAsync(buffer, cancellationToken).AsTask();
            var completed = await Task.WhenAny(read, owner._broken.Task);

            // The abandoned read fails when the socket closes. Nothing waits for that error.
            _ = read.ContinueWith(static task => _ = task.Exception, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return await completed;
        }

        /// <inheritdoc/>
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            owner._failWrites ? throw new IOException(FaultMessage) : base.WriteAsync(buffer, offset, count, cancellationToken);

        /// <inheritdoc/>
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            owner._failWrites ? throw new IOException(FaultMessage) : base.WriteAsync(buffer, cancellationToken);
    }
}
