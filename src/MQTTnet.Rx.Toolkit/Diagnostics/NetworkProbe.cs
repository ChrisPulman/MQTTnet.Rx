// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Finds the addresses of a host and connects to them.</summary>
/// <param name="target">The endpoint.</param>
/// <param name="limit">The longest duration of one connection attempt.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="resolve">Finds the addresses of a host name.</param>
internal sealed class NetworkProbe(DiagnosticTarget target, TimeSpan limit, TimeProvider timeProvider, Func<string, CancellationToken, Task<IPAddress[]>> resolve) : IDisposable
{
    /// <summary>Limits the number of tested addresses.</summary>
    private const int MaximumAddresses = 8;

    /// <summary>Stores the addresses in the order in which a client uses them.</summary>
    private readonly List<IPAddress> _addresses = [];

    /// <summary>Gets the first open connection.</summary>
    internal Socket? Connection { get; private set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Connection?.Dispose();

    /// <summary>Finds the addresses of the host.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The findings.</returns>
    internal async Task<DiagnosticResult> ResolveAsync(CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(target.Host, out var address))
        {
            _addresses.Add(address);
            return DiagnosticResult.Skipped($"{target.Host} is an IP address.");
        }

        var found = await resolve(target.Host, cancellationToken).ConfigureAwait(false);
        foreach (var item in found)
        {
            if (_addresses.Count < MaximumAddresses && (target.AddressFamily == AddressFamily.Unspecified || target.AddressFamily == item.AddressFamily))
            {
                _addresses.Add(item);
            }
        }

        var text = $"{target.Host}: {string.Join(", ", (object[])found)}";
        return _addresses.Count != 0
            ? DiagnosticResult.Passed(text)
            : DiagnosticResult.Failed(
                $"{text}. The settings use only {target.AddressFamily}.",
                "The host has no address of the selected family. Select another address family in the transport options.");
    }

    /// <summary>Connects to all addresses at the same time and keeps the first connection in address order.</summary>
    /// <param name="cancellationToken">Cancels the attempts.</param>
    /// <returns>The findings.</returns>
    internal async Task<DiagnosticResult> ConnectAsync(CancellationToken cancellationToken)
    {
        var attempts = await Task.WhenAll(_addresses.ConvertAll(address => ConnectAsync(address, cancellationToken))).ConfigureAwait(false);
        Exception? failure = null;
        foreach (var attempt in attempts)
        {
            failure ??= attempt.Failure;
            if (Connection is null)
            {
                Connection = attempt.Socket;
            }
            else
            {
                attempt.Socket?.Dispose();
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var text = $"Port {target.Port.ToString(CultureInfo.InvariantCulture)}. {string.Join(" ", (object[])attempts)}";
        if (failure is null)
        {
            return DiagnosticResult.Passed(text);
        }

        return Connection is null
            ? DiagnosticResult.Failed(text, DiagnosticFailure.FindHint(DiagnosticStage.Tcp, failure))
            : DiagnosticResult.Warning(text, "Not every address of the host works, so some connections take longer. Correct the DNS entry, or select the address family that works.");
    }

    /// <summary>Connects to one address.</summary>
    /// <param name="address">The address.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The connection or the failure.</returns>
    private async Task<Attempt> ConnectAsync(IPAddress address, CancellationToken cancellationToken)
    {
        var start = timeProvider.GetTimestamp();
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            _ = await OperationDeadline.RunAsync("The connection attempt", limit, timeProvider, Exchange, cancellationToken).ConfigureAwait(false);
            return new(address, timeProvider.GetElapsedTime(start), socket, null);
        }
        catch (Exception exception)
        {
            socket.Dispose();
            return new(address, timeProvider.GetElapsedTime(start), null, exception);
        }

        async Task<bool> Exchange(CancellationToken token)
        {
            await socket.ConnectAsync(address, target.Port, token).ConfigureAwait(false);
            return true;
        }
    }

    /// <summary>Stores the result of one connection attempt.</summary>
    /// <param name="Address">The address.</param>
    /// <param name="Duration">The time used.</param>
    /// <param name="Socket">The connection, or null after a failure.</param>
    /// <param name="Failure">The failure, or null.</param>
    private sealed record Attempt(IPAddress Address, TimeSpan Duration, Socket? Socket, Exception? Failure)
    {
        /// <inheritdoc/>
        public override string ToString() => Failure is null
            ? string.Create(CultureInfo.InvariantCulture, $"{Address}: connected in {Duration.TotalMilliseconds:0.0} ms.")
            : $"{Address}: {Failure.Message.TrimEnd('.')}.";
    }
}
