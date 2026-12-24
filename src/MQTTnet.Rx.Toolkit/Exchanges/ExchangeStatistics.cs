// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Diagnostics;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Counts the exchanges of one kind and direction. The tracker that owns it serializes all access.</summary>
/// <param name="source">The connection end that observes the packets.</param>
/// <param name="name">The kind and the direction of the exchanges.</param>
internal sealed class ExchangeStatistics(string source, string name)
{
    /// <summary>The number of latest durations used for the summary.</summary>
    private const int DurationCount = 1_000;

    /// <summary>Stores the time until the last answer.</summary>
    private readonly DurationStatistics _durations = new(DurationCount);

    /// <summary>Stores the number of interrupted exchanges and of answers without a request.</summary>
    private long _incomplete;

    /// <summary>Stores the number of refused exchanges.</summary>
    private long _refused;

    /// <summary>Gets or sets the number of open exchanges.</summary>
    internal long Open { get; set; }

    /// <summary>Gets or sets the number of exchanges with repeated packets.</summary>
    internal long Repeated { get; set; }

    /// <summary>Gets or sets the number of slow exchanges.</summary>
    internal long Slow { get; set; }

    /// <summary>Counts an exchange that has ended.</summary>
    /// <param name="exchange">The exchange.</param>
    internal void Add(PacketExchange exchange)
    {
        _refused += (exchange.Findings & ExchangeFindings.Refused) != 0 ? 1 : 0;
        if ((exchange.Findings & ExchangeFindings.Incomplete) != 0)
        {
            _incomplete++;
            return;
        }

        _durations.Add(exchange.GetDuration(exchange.First.Timestamp));
    }

    /// <summary>Creates the row of the statistics table.</summary>
    /// <returns>The row.</returns>
    internal ExchangeSummary Summarize()
    {
        var durations = _durations.Summarize();
        return new(
            source,
            name,
            durations.Count,
            Open,
            Slow,
            Repeated,
            _refused,
            _incomplete,
            DurationText.Format(durations.Average),
            DurationText.Format(durations.Percentile95),
            DurationText.Format(durations.Maximum));
    }
}
