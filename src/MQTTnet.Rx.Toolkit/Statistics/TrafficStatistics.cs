// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Statistics;

/// <summary>
/// Counts observed messages. The messages seen by the Toolkit client and by the embedded broker are counted separately, because both see
/// the same message when the client is connected to the embedded broker. All members can be used from any thread.
/// </summary>
/// <param name="timeProvider">The clock.</param>
/// <param name="maximumTopics">The largest number of topics listed for each place.</param>
internal sealed class TrafficStatistics(TimeProvider timeProvider, int maximumTopics)
{
    /// <summary>The largest number of topics used by the application.</summary>
    internal const int DefaultMaximumTopics = 20_000;

    /// <summary>Protects the counters.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the traffic seen by the client.</summary>
    private TrafficCounter _client = new(maximumTopics);

    /// <summary>Stores the traffic seen by the embedded broker.</summary>
    private TrafficCounter _broker = new(maximumTopics);

    /// <summary>Stores when the statistics started.</summary>
    private long _start = timeProvider.GetTimestamp();

    /// <summary>Counts a message.</summary>
    /// <param name="message">The observed message.</param>
    internal void Add(ObservedMessage message)
    {
        lock (_gate)
        {
            Select(message.Origin).Add(message.Message, timeProvider.GetElapsedTime(_start));
        }
    }

    /// <summary>Reads the traffic observed at one place.</summary>
    /// <param name="origin">The place.</param>
    /// <param name="silenceLimit">The longest expected silence of a topic, or null to derive it from the usual interval of the topic.</param>
    /// <returns>The traffic.</returns>
    internal TrafficReading Read(MessageOrigin origin, TimeSpan? silenceLimit)
    {
        lock (_gate)
        {
            return Select(origin).Read(timeProvider.GetElapsedTime(_start), silenceLimit);
        }
    }

    /// <summary>Starts all counters again.</summary>
    internal void Reset()
    {
        lock (_gate)
        {
            _client = new(maximumTopics);
            _broker = new(maximumTopics);
            _start = timeProvider.GetTimestamp();
        }
    }

    /// <summary>Selects the counters of a place.</summary>
    /// <param name="origin">The place.</param>
    /// <returns>The counters.</returns>
    private TrafficCounter Select(MessageOrigin origin) => origin == MessageOrigin.Broker ? _broker : _client;
}
