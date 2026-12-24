// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Combines equal problems, so that a frequent problem occupies one entry. The number of entries is limited for each kind.</summary>
/// <param name="timeProvider">The clock used for timestamps.</param>
internal sealed class BrokerIncidentLog(TimeProvider timeProvider)
{
    /// <summary>The number of different problems that are listed for each kind.</summary>
    internal const int MaximumPerKind = 200;

    /// <summary>The number of kinds.</summary>
    private const int KindCount = 4;

    /// <summary>Protects the entries and the counts.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the position of each problem in <see cref="_incidents"/>.</summary>
    private readonly Dictionary<(BrokerIncidentKind Kind, string ClientId, string Detail), int> _positions = [];

    /// <summary>Stores the problems in the order of their first occurrence.</summary>
    private readonly List<BrokerIncident> _incidents = [];

    /// <summary>Counts the listed problems of each kind.</summary>
    private readonly int[] _listed = new int[KindCount];

    /// <summary>Counts the occurrences of each kind.</summary>
    private readonly long[] _totals = new long[KindCount];

    /// <summary>Counts the occurrences that are not part of a listed problem.</summary>
    private long _unlisted;

    /// <summary>Adds an occurrence of a problem.</summary>
    /// <param name="kind">The kind of the problem.</param>
    /// <param name="clientId">The affected client.</param>
    /// <param name="detail">The topic or the reason.</param>
    internal void Report(BrokerIncidentKind kind, string clientId, string detail)
    {
        lock (_gate)
        {
            _totals[(int)kind]++;
            if (_positions.TryGetValue((kind, clientId, detail), out var position))
            {
                var incident = _incidents[position];
                _incidents[position] = incident with { Count = incident.Count + 1, LastSeen = timeProvider.GetLocalNow() };
                return;
            }

            if (_listed[(int)kind] == MaximumPerKind)
            {
                _unlisted++;
                return;
            }

            _listed[(int)kind]++;
            _positions.Add((kind, clientId, detail), _incidents.Count);
            _incidents.Add(new(kind, clientId, detail, 1, timeProvider.GetLocalNow()));
        }
    }

    /// <summary>Removes the listed problems. The totals stay.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _positions.Clear();
            _incidents.Clear();
            Array.Clear(_listed);
            _unlisted = 0;
        }
    }

    /// <summary>Copies the current state.</summary>
    /// <returns>The problems, starting with the newest, the totals and the number of occurrences that are not listed.</returns>
    internal (BrokerIncident[] Incidents, BrokerIncidentTotals Totals, long Unlisted) Capture()
    {
        lock (_gate)
        {
            var incidents = _incidents.ToArray();
            Array.Reverse(incidents);
            return (
                incidents,
                new(
                    _totals[(int)BrokerIncidentKind.ConnectionDenied],
                    _totals[(int)BrokerIncidentKind.ClientReplaced],
                    _totals[(int)BrokerIncidentKind.MessageDropped],
                    _totals[(int)BrokerIncidentKind.NoSubscriber]),
                _unlisted);
        }
    }
}
