// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.MessageChecks;

/// <summary>Groups issues by check and topic, so that a repeated problem uses one row. All members can be used from any thread.</summary>
/// <param name="maximumGroups">The largest number of groups.</param>
internal sealed class IssueLog(int maximumGroups)
{
    /// <summary>The largest number of groups used by the application.</summary>
    internal const int DefaultMaximumGroups = 1_000;

    /// <summary>Protects the groups.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the groups in the order of their first message.</summary>
    private readonly List<IssueGroup> _groups = [];

    /// <summary>Stores the position of each group.</summary>
    private readonly Dictionary<(IssueKind Kind, string Topic), int> _positions = [];

    /// <summary>Stores the number of findings that are not listed.</summary>
    private long _unlisted;

    /// <summary>Adds a finding to its group.</summary>
    /// <param name="message">The message that failed the check.</param>
    /// <param name="kind">The check.</param>
    /// <param name="detail">Describes the problem.</param>
    internal void Add(ObservedMessage message, IssueKind kind, string detail)
    {
        var (time, topic) = (message.Message.Timestamp, message.Message.Topic);
        var isBroker = message.Origin == MessageOrigin.Broker;
        lock (_gate)
        {
            if (!_positions.TryGetValue((kind, topic), out var position))
            {
                if (_groups.Count >= maximumGroups)
                {
                    _unlisted++;
                    return;
                }

                position = _groups.Count;
                _positions.Add((kind, topic), position);
                _groups.Add(new(kind, topic, 0, 0, time, time, detail));
            }

            var group = _groups[position];
            _groups[position] = group with
            {
                ClientCount = group.ClientCount + (isBroker ? 0 : 1),
                BrokerCount = group.BrokerCount + (isBroker ? 1 : 0),
                LastSeen = time,
                Detail = detail,
            };
        }
    }

    /// <summary>Removes every issue.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _groups.Clear();
            _positions.Clear();
            _unlisted = 0;
        }
    }

    /// <summary>Reads all issues.</summary>
    /// <returns>The issues.</returns>
    internal IssueReport Read()
    {
        lock (_gate)
        {
            return new([.. _groups], _unlisted);
        }
    }
}
