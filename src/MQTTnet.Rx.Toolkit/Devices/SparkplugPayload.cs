// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Contains the decoded payload of a Sparkplug B message.</summary>
/// <param name="Timestamp">The time at which the message was sent, or null.</param>
/// <param name="Sequence">The sequence number, or null.</param>
/// <param name="Metrics">The metrics.</param>
internal sealed record SparkplugPayload(ulong? Timestamp, ulong? Sequence, List<SparkplugMetric> Metrics)
{
    /// <summary>Reads a payload.</summary>
    /// <param name="data">The payload.</param>
    /// <returns>The content.</returns>
    /// <exception cref="FormatException">The payload is damaged.</exception>
    internal static SparkplugPayload Read(ReadOnlySpan<byte> data)
    {
        const int timestampField = 1;
        const int metricField = 2;
        const int sequenceField = 3;
        ulong? timestamp = null;
        ulong? sequence = null;
        List<SparkplugMetric> metrics = [];
        var reader = new ProtobufReader(data);
        while (reader.Read())
        {
            switch (reader.Field)
            {
                case timestampField:
                {
                    timestamp = reader.Number;
                    break;
                }

                case metricField:
                {
                    metrics.Add(SparkplugMetric.Read(reader.Bytes));
                    break;
                }

                case sequenceField:
                {
                    sequence = reader.Number;
                    break;
                }
            }
        }

        return new(timestamp, sequence, metrics);
    }

    /// <summary>Finds the number that connects the birth and the death of a session.</summary>
    /// <returns>The number, or null.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ulong? FindSession() => Metrics.Find(static metric => metric.Name == "bdSeq")?.Number;
}
