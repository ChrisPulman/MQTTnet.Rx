// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;

namespace MQTTnet.Rx.Testing;

/// <summary>Hands out loopback ports that no other test uses.</summary>
/// <remarks>
/// The ports are below the range that operating systems use for outgoing connections. Each test process locks a block of
/// ports until it ends, so test projects can run at the same time.
/// </remarks>
internal static class LoopbackPorts
{
    /// <summary>The first port of the range.</summary>
    private const int FirstPort = 20_000;

    /// <summary>The first port after the range.</summary>
    private const int EndPort = 32_000;

    /// <summary>The number of ports in one block.</summary>
    private const int BlockSize = 500;

    /// <summary>Protects the block of this process.</summary>
    private static readonly Lock Gate = new();

    /// <summary>The open lock files of this process.</summary>
    private static readonly List<FileStream> Claims = [];

    /// <summary>The next port of the current block.</summary>
    private static int _next;

    /// <summary>The first port after the current block.</summary>
    private static int _end;

    /// <summary>Takes a free port. A process gets each port only once.</summary>
    /// <returns>The port.</returns>
    /// <exception cref="InvalidOperationException">Other test processes use all ports.</exception>
    internal static int Take()
    {
        lock (Gate)
        {
            while (true)
            {
                if (_next == _end)
                {
                    ClaimBlock();
                }

                var port = _next++;
                if (IsFree(port))
                {
                    return port;
                }
            }
        }
    }

    /// <summary>Locks the first block that no other process uses.</summary>
    /// <exception cref="InvalidOperationException">Other test processes use all ports.</exception>
    private static void ClaimBlock()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"mqttnet-rx-ports-{Environment.UserName}"));
        for (var first = FirstPort; first < EndPort; first += BlockSize)
        {
            try
            {
                Claims.Add(new(Path.Combine(folder.FullName, $"{first}.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
                _next = first;
                _end = first + BlockSize;
                return;
            }
            catch (IOException)
            {
                // This process or another one uses the block.
            }
        }

        throw new InvalidOperationException("Other test processes use all test ports.");
    }

    /// <summary>Checks whether a program outside the tests uses a port.</summary>
    /// <param name="port">The port.</param>
    /// <returns><see langword="true"/> when the port is free.</returns>
    private static bool IsFree(int port)
    {
        using var listener = new TcpListener(IPAddress.Loopback, port);
        try
        {
            listener.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
