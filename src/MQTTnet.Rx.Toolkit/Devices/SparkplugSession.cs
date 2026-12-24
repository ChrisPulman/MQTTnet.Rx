// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Stores what the messages of a Sparkplug B edge node or device refer to.</summary>
internal sealed class SparkplugSession
{
    /// <summary>The number of sequence numbers before they start again.</summary>
    private const int SequenceLength = 256;

    /// <summary>The largest number of messages between a message and its repetition.</summary>
    private const int MaximumDelay = 16;

    /// <summary>Stores the names by alias.</summary>
    private readonly Dictionary<ulong, string> _aliases = [];

    /// <summary>Stores the data types by name.</summary>
    private readonly Dictionary<string, SparkplugDataType> _dataTypes = [with(StringComparer.Ordinal)];

    /// <summary>Stores the time of the birth.</summary>
    private ulong? _birthTime;

    /// <summary>Stores the number that connects the birth and the death of an edge node.</summary>
    private ulong? _number;

    /// <summary>Stores the last sequence number of an edge node.</summary>
    private ulong? _sequence;

    /// <summary>Gets a value indicating whether the birth was received.</summary>
    internal bool IsBorn { get; private set; }

    /// <summary>Gets the number of messages that were not received.</summary>
    internal int LostCount { get; private set; }

    /// <summary>Starts again with a new birth.</summary>
    /// <param name="birth">The payload of the birth.</param>
    /// <returns><see langword="false"/> when the birth is a repetition of the current one.</returns>
    internal bool Begin(SparkplugPayload birth)
    {
        // A message can arrive twice, for example from the client and from the embedded broker.
        if (birth.Timestamp is not null && birth.Timestamp == _birthTime)
        {
            return false;
        }

        IsBorn = true;
        _birthTime = birth.Timestamp;
        _number = birth.FindSession();
        _sequence = null;
        _aliases.Clear();
        _dataTypes.Clear();
        LostCount = 0;
        return true;
    }

    /// <summary>Determines whether a death belongs to an earlier session.</summary>
    /// <param name="death">The payload of the death.</param>
    /// <returns><see langword="true"/> when the death must be ignored.</returns>
    internal bool IsOutdated(SparkplugPayload death) => _number is not null && death.FindSession() is { } ended && ended != _number;

    /// <summary>Completes a metric with its name and its data type from the birth.</summary>
    /// <param name="metric">The metric.</param>
    /// <returns>The metric. Its name contains the alias when the name is not known.</returns>
    internal SparkplugMetric Resolve(SparkplugMetric metric)
    {
        var name = metric.Name;
        if (name.Length == 0 && metric.Alias is { } alias)
        {
            name = _aliases.GetValueOrDefault(alias) ?? $"Alias {alias.ToString(CultureInfo.InvariantCulture)}";
        }

        var type = metric.DataType == SparkplugDataType.Unknown ? _dataTypes.GetValueOrDefault(name) : metric.DataType;
        return metric with { Name = name, DataType = type };
    }

    /// <summary>Keeps the name and the data type of a metric of a birth.</summary>
    /// <param name="metric">The metric.</param>
    internal void Learn(SparkplugMetric metric)
    {
        _dataTypes[metric.Name] = metric.DataType;
        if (metric.Alias is { } alias)
        {
            _aliases[alias] = metric.Name;
        }
    }

    /// <summary>Checks the sequence number of a message.</summary>
    /// <param name="sequence">The sequence number, or null when the payload does not contain it.</param>
    /// <returns><see langword="false"/> when the message is a repetition.</returns>
    internal bool Track(ulong? sequence)
    {
        if (sequence is null)
        {
            return true;
        }

        var lost = _sequence is null ? 0 : (int)((sequence.Value - _sequence.Value - 1) % SequenceLength);
        if (lost >= SequenceLength - MaximumDelay)
        {
            return false;
        }

        LostCount += lost;
        _sequence = sequence;
        return true;
    }
}
