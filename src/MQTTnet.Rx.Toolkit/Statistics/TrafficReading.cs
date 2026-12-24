// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Statistics;

/// <summary>The traffic observed at one place at the time of a reading.</summary>
/// <param name="Count">The number of messages.</param>
/// <param name="Bytes">The sum of all payload sizes.</param>
/// <param name="MessageRate">The messages per second during the last seconds.</param>
/// <param name="ByteRate">The payload bytes per second during the last seconds.</param>
/// <param name="PeakMessages">The largest number of messages in one second.</param>
/// <param name="MessageHistory">The messages of each second, starting with the oldest.</param>
/// <param name="ByteHistory">The payload bytes of each second, starting with the oldest.</param>
/// <param name="Topics">The traffic of each listed topic.</param>
/// <param name="UnlistedCount">The number of messages on topics that are not listed, because the list is full.</param>
internal sealed record TrafficReading(
    long Count,
    long Bytes,
    double MessageRate,
    double ByteRate,
    long PeakMessages,
    IReadOnlyList<double> MessageHistory,
    IReadOnlyList<double> ByteHistory,
    IReadOnlyList<TopicTraffic> Topics,
    long UnlistedCount);
