// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Remembers the topic aliases that a broker defines during one connection.</summary>
internal sealed class InboundTopicAliasMap
{
    /// <summary>Stores the topics keyed by alias.</summary>
    private readonly Dictionary<ushort, string> _topics = [];

    /// <summary>Forgets every alias, because aliases end with their connection.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Reset() => _topics.Clear();

    /// <summary>Resolves the topic of a received message and stores new aliases.</summary>
    /// <param name="alias">The received alias, or zero when none was sent.</param>
    /// <param name="topic">The received topic, which is empty when only the alias was sent.</param>
    /// <param name="resolved">The complete topic, or the received topic when the alias is unknown.</param>
    /// <returns><see langword="true"/> unless the broker used an alias that it did not define.</returns>
    internal bool TryResolve(ushort alias, string topic, out string resolved)
    {
        resolved = topic;
        if (alias == 0)
        {
            return true;
        }

        if (topic.Length > 0)
        {
            _topics[alias] = topic;
            return true;
        }

        if (!_topics.TryGetValue(alias, out var known))
        {
            return false;
        }

        resolved = known;
        return true;
    }
}
