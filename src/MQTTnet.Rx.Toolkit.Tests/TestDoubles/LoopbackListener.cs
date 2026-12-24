// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>A TCP server on a free IPv4 loopback port that answers the first bytes of each client with scripted bytes.</summary>
internal sealed class LoopbackListener : IAsyncDisposable
{
    /// <summary>Ends the server.</summary>
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>Stores the running conversations.</summary>
    private readonly ConcurrentBag<Task> _conversations = [];

    /// <summary>Accepts connections.</summary>
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    /// <summary>Stores the task that accepts connections.</summary>
    private readonly Task _accepting;

    /// <summary>Counts the accepted connections.</summary>
    private int _connectionCount;

    /// <summary>Initializes a new instance of the <see cref="LoopbackListener"/> class.</summary>
    /// <param name="answers">The answer for each connection. The last one repeats. A connection stays open until the client leaves.</param>
    internal LoopbackListener(params byte[][] answers)
    {
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _accepting = AcceptAsync(answers);
    }

    /// <summary>Gets the number of accepted connections.</summary>
    internal int ConnectionCount => Volatile.Read(ref _connectionCount);

    /// <summary>Gets the TCP port.</summary>
    internal int Port { get; }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        await _accepting;
        await Task.WhenAll(_conversations);
        _listener.Dispose();
        _stopping.Dispose();
    }

    /// <summary>Accepts connections until the server ends.</summary>
    /// <param name="answers">The answer for each connection.</param>
    /// <returns>The asynchronous loop.</returns>
    private async Task AcceptAsync(byte[][] answers)
    {
        try
        {
            while (true)
            {
                var client = await _listener.AcceptTcpClientAsync(_stopping.Token);
                var index = Interlocked.Increment(ref _connectionCount) - 1;
                _conversations.Add(TalkAsync(client, answers[Math.Min(index, answers.Length - 1)]));
            }
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // The test has ended.
        }
    }

    /// <summary>Talks to one client. A connection closed by the client is normal.</summary>
    /// <param name="client">The connection.</param>
    /// <param name="answer">The answer.</param>
    /// <returns>The asynchronous conversation.</returns>
    private async Task TalkAsync(TcpClient client, byte[] answer)
    {
        const int bufferSize = 4096;
        var buffer = new byte[bufferSize];
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                if (await stream.ReadAsync(buffer, _stopping.Token) > 0)
                {
                    await stream.WriteAsync(answer, _stopping.Token);
                }

                await stream.CopyToAsync(Stream.Null, _stopping.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or IOException)
            {
                System.Diagnostics.Trace.TraceInformation("A test connection ended: {0}", exception.Message);
            }
        }
    }
}
