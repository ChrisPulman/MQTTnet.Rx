// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Finds brokers that announce themselves with multicast DNS.</summary>
/// <param name="target">The address that receives the queries.</param>
/// <param name="reportAnswers">Receives the number of answers after each processed one. It runs on a thread pool thread.</param>
/// <param name="timeProvider">The clock.</param>
internal sealed class MulticastDnsBrowser(IPEndPoint target, Action<int> reportAnswers, TimeProvider timeProvider)
{
    /// <summary>The number of queries. A query is repeated because wireless networks lose multicast packets.</summary>
    internal const int QueryCount = 4;

    /// <summary>The time after a query in which answers are collected.</summary>
    internal static readonly TimeSpan QueryInterval = TimeSpan.FromMilliseconds(750);

    /// <summary>The address and port of multicast DNS.</summary>
    internal static readonly IPEndPoint MulticastTarget = new(IPAddress.Parse("224.0.0.251"), 5353);

    /// <summary>The largest accepted message.</summary>
    private const int MaximumMessageSize = 9000;

    /// <summary>The hop limit required for multicast DNS.</summary>
    private const int HopLimit = 255;

    /// <summary>Counts the processed answers.</summary>
    private int _answers;

    /// <summary>Searches with every network connection at the same time.</summary>
    /// <param name="addresses">The addresses of the network connections.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The brokers. A broker in several networks can occur more than once.</returns>
    /// <exception cref="OperationCanceledException">The search was cancelled.</exception>
    /// <exception cref="SocketException">No network connection can send a query.</exception>
    internal async Task<List<DiscoveredBroker>> RunAsync(List<IPAddress> addresses, CancellationToken cancellationToken)
    {
        Volatile.Write(ref _answers, 0);
        List<DiscoveredBroker> brokers = [];
        SocketException? failure = null;
        var isSent = false;
        foreach (var search in addresses.ConvertAll(address => SearchAsync(address, cancellationToken)))
        {
            try
            {
                brokers.AddRange(await search.ConfigureAwait(false));
                isSent = true;
            }
            catch (SocketException exception)
            {
                // Some network connections, such as VPN tunnels, do not support multicast.
                failure = exception;
            }
        }

        return isSent || failure is null ? brokers : throw failure;
    }

    /// <summary>Collects answers until the search ends.</summary>
    /// <param name="socket">The socket.</param>
    /// <param name="directory">Receives the records.</param>
    /// <param name="cancellationToken">Ends the search.</param>
    /// <returns>The asynchronous loop.</returns>
    private async Task ReceiveAsync(Socket socket, ServiceDirectory directory, CancellationToken cancellationToken)
    {
        var buffer = new byte[MaximumMessageSize];
        try
        {
            while (true)
            {
                var length = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
                directory.Add(DnsResponseReader.Read(buffer.AsSpan(0, length)));
                reportAnswers(Interlocked.Increment(ref _answers));
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException)
        {
            // The caller ends the search. The answers received so far remain valid.
        }
    }

    /// <summary>Searches with one network connection. Answers arrive directly, because the query does not come from the multicast DNS port.</summary>
    /// <param name="address">The address of the network connection.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The brokers.</returns>
    private async Task<List<DiscoveredBroker>> SearchAsync(IPAddress address, CancellationToken cancellationToken)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.Bind(new IPEndPoint(address, 0));
        socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, address.GetAddressBytes());
        socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, HopLimit);
        var directory = new ServiceDirectory();
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await Task.WhenAll(SendAsync(socket, directory, stopping, cancellationToken), ReceiveAsync(socket, directory, stopping.Token)).ConfigureAwait(false);
        return directory.GetBrokers();
    }

    /// <summary>Sends all queries and then ends the search.</summary>
    /// <param name="socket">The socket.</param>
    /// <param name="directory">Supplies the queries.</param>
    /// <param name="stopping">Ends the collection of answers.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The asynchronous queries.</returns>
    private async Task SendAsync(Socket socket, ServiceDirectory directory, CancellationTokenSource stopping, CancellationToken cancellationToken)
    {
        try
        {
            for (var query = 0; query < QueryCount; query++)
            {
                _ = await socket.SendToAsync(directory.CreateQuery(), target, cancellationToken).ConfigureAwait(false);
                await Task.Delay(QueryInterval, timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            await stopping.CancelAsync().ConfigureAwait(false);
        }
    }
}
