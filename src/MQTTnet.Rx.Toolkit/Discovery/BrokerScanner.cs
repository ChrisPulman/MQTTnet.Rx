// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Checks many ports with a limited rate.</summary>
/// <param name="check">Checks one port of a host.</param>
/// <param name="timeProvider">The clock.</param>
internal sealed class BrokerScanner(Func<string, ProbePort, CancellationToken, Task<ProbeResult>> check, TimeProvider timeProvider) : IDisposable
{
    /// <summary>Limits the number of checks at the same time.</summary>
    internal const int MaximumParallelChecks = 32;

    /// <summary>The shortest time between the start of two checks.</summary>
    internal static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(20);

    /// <summary>Allows one check at a time to start.</summary>
    private readonly SemaphoreSlim _turn = new(1);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _turn.Dispose();

    /// <summary>Checks every port of every host. The hosts of a subnet are checked port by port, so that no host gets a burst of connections.</summary>
    /// <param name="hosts">The hosts.</param>
    /// <param name="ports">The ports.</param>
    /// <param name="report">Receives each result on a thread pool thread.</param>
    /// <param name="cancellationToken">Cancels the scan.</param>
    /// <returns>The asynchronous scan.</returns>
    /// <exception cref="OperationCanceledException">The scan was cancelled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task RunAsync(List<string> hosts, List<ProbePort> ports, Action<ProbeResult> report, CancellationToken cancellationToken) => Parallel.ForEachAsync(
        Combine(hosts, ports),
        new ParallelOptions { MaxDegreeOfParallelism = MaximumParallelChecks, CancellationToken = cancellationToken },
        async (target, token) =>
        {
            await _turn.WaitAsync(token).ConfigureAwait(false);
            try
            {
                await Task.Delay(Pace, timeProvider, token).ConfigureAwait(false);
            }
            finally
            {
                _ = _turn.Release();
            }

            report(await check(target.Host, target.Port, token).ConfigureAwait(false));
        });

    /// <summary>Lists every combination of a host and a port.</summary>
    /// <param name="hosts">The hosts.</param>
    /// <param name="ports">The ports.</param>
    /// <returns>The combinations, with all hosts for the first port first.</returns>
    private static IEnumerable<(string Host, ProbePort Port)> Combine(List<string> hosts, List<ProbePort> ports)
    {
        foreach (var port in ports)
        {
            foreach (var host in hosts)
            {
                yield return (host, port);
            }
        }
    }
}
