// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Keeps the latest ended exchanges and the statistics. The tracker that owns it serializes all access.</summary>
internal sealed class ExchangeHistory
{
    /// <summary>The number of kept exchanges with findings.</summary>
    internal const int FindingCapacity = 1_000;

    /// <summary>The number of kept exchanges without findings.</summary>
    internal const int NormalCapacity = 500;

    /// <summary>The number of open exchanges in a report.</summary>
    internal const int ListedOpen = 500;

    /// <summary>The number of topics for which repeated deliveries are listed.</summary>
    private const int MaximumOverlaps = 200;

    /// <summary>The age from which an open exchange is listed. Younger ones are part of normal traffic.</summary>
    private static readonly TimeSpan ListedAge = TimeSpan.FromMilliseconds(250);

    /// <summary>Stores the latest exchanges with findings.</summary>
    private readonly Queue<PacketExchange> _findings = [];

    /// <summary>Stores the latest exchanges without findings.</summary>
    private readonly Queue<PacketExchange> _normal = [];

    /// <summary>Stores the listed deliveries to several subscriptions, keyed by topic.</summary>
    private readonly Dictionary<string, PacketExchange> _overlaps = [with(StringComparer.Ordinal)];

    /// <summary>Stores the statistics of each observer, kind and direction.</summary>
    private readonly SortedDictionary<(MessageOrigin Origin, ExchangeKind Kind, bool IsToBroker), ExchangeStatistics> _statistics = [];

    /// <summary>Counts removed exchanges with findings.</summary>
    private long _removed;

    /// <summary>Gets the statistics of an exchange.</summary>
    /// <param name="exchange">The exchange.</param>
    /// <returns>The statistics.</returns>
    internal ExchangeStatistics GetStatistics(PacketExchange exchange)
    {
        var key = (exchange.First.Origin, exchange.Kind, exchange.IsToBroker);
        if (!_statistics.TryGetValue(key, out var statistics))
        {
            statistics = new(exchange.First.Source, $"{ExchangeText.GetName(exchange.Kind)} {ExchangeText.GetDirection(exchange.IsToBroker).ToLowerInvariant()}");
            _statistics.Add(key, statistics);
        }

        return statistics;
    }

    /// <summary>Stores an ended exchange.</summary>
    /// <param name="exchange">The exchange.</param>
    internal void Add(PacketExchange exchange)
    {
        GetStatistics(exchange).Add(exchange);
        if (exchange.Findings != ExchangeFindings.None)
        {
            AddFinding(exchange);
            return;
        }

        _normal.Enqueue(exchange);
        if (_normal.Count > NormalCapacity)
        {
            _ = _normal.Dequeue();
        }
    }

    /// <summary>Gets the listed deliveries of a topic.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The exchange, or null when the topic is not listed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal PacketExchange? GetOverlap(string topic) => _overlaps.GetValueOrDefault(topic);

    /// <summary>Lists a topic whose messages arrive more than once.</summary>
    /// <param name="exchange">The exchange that collects the deliveries.</param>
    /// <returns>The same exchange.</returns>
    internal PacketExchange AddOverlap(PacketExchange exchange)
    {
        if (_overlaps.Count >= MaximumOverlaps)
        {
            _overlaps.Clear();
        }

        _overlaps.Add(exchange.First.Topic, exchange);
        AddFinding(exchange);
        return exchange;
    }

    /// <summary>Forgets everything except the open exchanges.</summary>
    /// <param name="open">The open exchanges.</param>
    internal void Clear(IEnumerable<PacketExchange> open)
    {
        _findings.Clear();
        _normal.Clear();
        _overlaps.Clear();
        _statistics.Clear();
        _removed = 0;
        foreach (var exchange in open)
        {
            GetStatistics(exchange).Open++;
        }
    }

    /// <summary>Describes the exchanges.</summary>
    /// <param name="open">The open exchanges.</param>
    /// <param name="now">The current time.</param>
    /// <param name="ignored">The number of requests that were not followed.</param>
    /// <returns>The report.</returns>
    internal ExchangeReport CreateReport(IReadOnlyCollection<PacketExchange> open, DateTimeOffset now, long ignored)
    {
        List<PacketExchange> listed = [];
        foreach (var exchange in open)
        {
            if (exchange.GetDuration(now) >= ListedAge)
            {
                listed.Add(exchange);
            }
        }

        // The oldest exchanges are the most interesting ones when many are open.
        listed.Sort(static (x, y) => x.Id.CompareTo(y.Id));
        List<ExchangeRow> rows = [];
        AddRows(rows, listed.GetRange(0, Math.Min(listed.Count, ListedOpen)), now);
        AddRows(rows, _findings, now);
        AddRows(rows, _normal, now);
        rows.Sort(static (x, y) => y.Id.CompareTo(x.Id));
        List<ExchangeSummary> summaries = [];
        foreach (var statistics in _statistics.Values)
        {
            summaries.Add(statistics.Summarize());
        }

        return new(rows, summaries, open.Count, _removed, ignored);
    }

    /// <summary>Adds the rows of ended exchanges.</summary>
    /// <param name="rows">The rows to extend.</param>
    /// <param name="exchanges">The exchanges.</param>
    /// <param name="now">The current time.</param>
    private static void AddRows(List<ExchangeRow> rows, IEnumerable<PacketExchange> exchanges, DateTimeOffset now)
    {
        foreach (var exchange in exchanges)
        {
            rows.Add(new(exchange, now));
        }
    }

    /// <summary>Stores an exchange with findings.</summary>
    /// <param name="exchange">The exchange.</param>
    private void AddFinding(PacketExchange exchange)
    {
        _findings.Enqueue(exchange);
        if (_findings.Count <= FindingCapacity)
        {
            return;
        }

        _ = _findings.Dequeue();
        _removed++;
    }
}
