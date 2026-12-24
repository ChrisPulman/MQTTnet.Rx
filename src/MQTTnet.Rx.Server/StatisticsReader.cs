// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Reads the load of a broker at once and then after every interval.</summary>
/// <param name="server">The broker.</param>
/// <param name="interval">The time between two reads.</param>
/// <param name="timeProvider">Provides the timer.</param>
internal sealed class StatisticsReader(
    MqttServer server,
    TimeSpan interval,
    TimeProvider timeProvider) : IServerTracker<MqttServerStatistics>
{
    /// <summary>Starts the reads.</summary>
    private readonly PeriodicTimer _timer = new(interval, timeProvider);

    /// <summary>Tracks the first read.</summary>
    private bool _started;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _timer.Dispose();

    /// <inheritdoc/>
    public async ValueTask<MqttServerStatistics> ReadAsync(CancellationToken cancellationToken)
    {
        if (_started)
        {
            _ = await _timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false);
        }

        _started = true;
        return await BrokerStatusReader.ReadStatisticsAsync(server).ConfigureAwait(false);
    }
}
