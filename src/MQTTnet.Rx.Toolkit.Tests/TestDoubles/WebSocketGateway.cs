// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>An HTTP server on a free IPv4 loopback port that forwards WebSocket messages to a broker and refuses other paths.</summary>
internal sealed class WebSocketGateway : IAsyncDisposable
{
    /// <summary>The path of the WebSocket.</summary>
    internal const string WebSocketPath = "/mqtt";

    /// <summary>The size of a transfer buffer.</summary>
    private const int BufferSize = 4096;

    /// <summary>Stores the running conversations.</summary>
    private readonly ConcurrentBag<Task> _conversations = [];

    /// <summary>Receives requests.</summary>
    private readonly HttpListener _listener = new();

    /// <summary>Stores the task that receives requests.</summary>
    private readonly Task _receiving;

    /// <summary>Initializes a new instance of the <see cref="WebSocketGateway"/> class.</summary>
    /// <param name="brokerPort">The port of the broker.</param>
    internal WebSocketGateway(int brokerPort)
    {
        Port = LoopbackBroker.FindPort();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port.ToString(CultureInfo.InvariantCulture)}/");
        _listener.Start();
        _receiving = ReceiveAsync(brokerPort);
    }

    /// <summary>Gets the TCP port.</summary>
    internal int Port { get; }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _listener.Close();
        await _receiving;
        await Task.WhenAll(_conversations);
    }

    /// <summary>Forwards a stream as WebSocket messages and ends the WebSocket with the stream.</summary>
    /// <param name="source">The stream.</param>
    /// <param name="target">The WebSocket.</param>
    /// <returns>The asynchronous transfer.</returns>
    private static async Task DownloadAsync(Stream source, WebSocket target)
    {
        var buffer = new byte[BufferSize];
        try
        {
            while (await source.ReadAsync(buffer) is var count and > 0)
            {
                await target.SendAsync(buffer.AsMemory(0, count), WebSocketMessageType.Binary, true, CancellationToken.None);
            }
        }
        finally
        {
            target.Abort();
        }
    }

    /// <summary>Forwards WebSocket messages to a stream and closes the stream with the WebSocket.</summary>
    /// <param name="source">The WebSocket.</param>
    /// <param name="target">The stream.</param>
    /// <returns>The asynchronous transfer.</returns>
    private static async Task UploadAsync(WebSocket source, Stream target)
    {
        var buffer = new byte[BufferSize];
        try
        {
            while (await source.ReceiveAsync(buffer.AsMemory(), CancellationToken.None) is { MessageType: WebSocketMessageType.Binary } received)
            {
                await target.WriteAsync(buffer.AsMemory(0, received.Count));
            }
        }
        finally
        {
            target.Close();
        }
    }

    /// <summary>Answers one request.</summary>
    /// <param name="context">The request.</param>
    /// <param name="brokerPort">The port of the broker.</param>
    /// <returns>The asynchronous conversation.</returns>
    private static async Task AnswerAsync(HttpListenerContext context, int brokerPort)
    {
        if (context.Request.Url?.AbsolutePath != WebSocketPath)
        {
            context.Response.StatusCode = (int)HttpStatusCode.NotFound;
            context.Response.Close();
            return;
        }

        try
        {
            var accepted = await context.AcceptWebSocketAsync("mqtt");
            using var socket = accepted.WebSocket;
            using var broker = new TcpClient();
            await broker.ConnectAsync(IPAddress.Loopback, brokerPort);
            var stream = broker.GetStream();
            await Task.WhenAll(UploadAsync(socket, stream), DownloadAsync(stream, socket));
        }
        catch (Exception exception) when (exception is WebSocketException or IOException or HttpListenerException or InvalidOperationException or OperationCanceledException)
        {
            System.Diagnostics.Trace.TraceInformation("A test connection ended: {0}", exception.Message);
        }
    }

    /// <summary>Receives requests until the server ends.</summary>
    /// <param name="brokerPort">The port of the broker.</param>
    /// <returns>The asynchronous loop.</returns>
    private async Task ReceiveAsync(int brokerPort)
    {
        try
        {
            while (true)
            {
                _conversations.Add(AnswerAsync(await _listener.GetContextAsync(), brokerPort));
            }
        }
        catch (Exception exception) when (exception is ObjectDisposedException or HttpListenerException)
        {
            System.Diagnostics.Trace.TraceInformation("The test gateway ended: {0}", exception.Message);
        }
    }
}
