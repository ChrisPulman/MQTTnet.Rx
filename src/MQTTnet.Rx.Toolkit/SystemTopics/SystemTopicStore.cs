// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.SystemTopics;

/// <summary>Keeps the latest value of every system topic. The number of topics is limited.</summary>
internal sealed class SystemTopicStore
{
    /// <summary>The number of topics that are kept.</summary>
    internal const int Maximum = 1_000;

    /// <summary>Stores the values by topic.</summary>
    private readonly Dictionary<string, SystemMetric> _metrics = [with(StringComparer.Ordinal)];

    /// <summary>Stores the latest number of every topic with a number.</summary>
    private readonly Dictionary<string, double> _numbers = [with(StringComparer.Ordinal)];

    /// <summary>Protects the values.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores whether topics were ignored because of the limit.</summary>
    private bool _isFull;

    /// <summary>Stores the value of a message.</summary>
    /// <param name="message">A message whose topic starts with <see cref="SystemTopicCatalog.Prefix"/>.</param>
    internal void Record(ReceivedMqttMessage message)
    {
        var isClientEvent = SystemTopicCatalog.TryGetClientEvent(message.Topic, out var summary, out var clientId);
        var topic = isClientEvent ? summary : message.Topic;
        var definition = SystemTopicCatalog.Describe(topic);
        lock (_gate)
        {
            if (!_metrics.ContainsKey(topic) && _metrics.Count == Maximum)
            {
                _isFull = true;
                return;
            }

            if (isClientEvent)
            {
                var name = topic.EndsWith("/disconnected", StringComparison.Ordinal) ? "Last disconnected client" : "Last connected client";
                _metrics[topic] = new(topic, definition.Group, name, clientId, string.Empty, message.Timestamp);
                return;
            }

            var number = SystemMetricFormat.Parse(message.Payload, definition.Unit);
            double? previous = _numbers.TryGetValue(topic, out var stored) ? stored : null;
            _metrics[topic] = new(
                topic,
                definition.Group,
                definition.Name,
                SystemMetricFormat.FormatValue(message.Payload, number, definition.Unit),
                SystemMetricFormat.FormatChange(previous, number, definition.Unit),
                message.Timestamp);
            if (number is { } current)
            {
                _numbers[topic] = current;
            }
        }
    }

    /// <summary>Removes all values.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _metrics.Clear();
            _numbers.Clear();
            _isFull = false;
        }
    }

    /// <summary>Copies the values.</summary>
    /// <param name="filter">The text that the topic, the name or the value must contain.</param>
    /// <returns>The values in display order, the number of all values and whether topics were ignored because of the limit.</returns>
    internal (IReadOnlyList<SystemMetric> Metrics, int Total, bool IsFull) Capture(string filter)
    {
        List<SystemMetric> metrics = [];
        lock (_gate)
        {
            foreach (var (topic, metric) in _metrics)
            {
                if (Matches(topic) || Matches(metric.Name) || Matches(metric.Value))
                {
                    metrics.Add(metric);
                }
            }

            metrics.Sort(Compare);
            return (metrics, _metrics.Count, _isFull);
        }

        bool Matches(string text) => text.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Compares two values by group, name and topic.</summary>
    /// <param name="x">The first value.</param>
    /// <param name="y">The second value.</param>
    /// <returns>The order.</returns>
    private static int Compare(SystemMetric x, SystemMetric y)
    {
        var group = x.Group.CompareTo(y.Group);
        var name = group == 0 ? string.CompareOrdinal(x.Name, y.Name) : group;
        return name == 0 ? string.CompareOrdinal(x.Topic, y.Topic) : name;
    }
}
