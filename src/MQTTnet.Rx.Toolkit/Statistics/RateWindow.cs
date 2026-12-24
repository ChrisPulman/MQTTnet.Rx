// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Statistics;

/// <summary>Counts messages and bytes in one-second steps of a limited time span. Members must be used under a common lock.</summary>
/// <param name="seconds">The number of complete seconds kept.</param>
internal sealed class RateWindow(int seconds)
{
    /// <summary>Stores the messages of each second. The second in progress uses one more place.</summary>
    private readonly long[] _messages = new long[seconds + 1];

    /// <summary>Stores the bytes of each second.</summary>
    private readonly long[] _bytes = new long[seconds + 1];

    /// <summary>Stores the second in progress.</summary>
    private long _second;

    /// <summary>Gets the largest number of messages in one second.</summary>
    internal long PeakMessages { get; private set; }

    /// <summary>Counts a message.</summary>
    /// <param name="second">The current second.</param>
    /// <param name="bytes">The payload size.</param>
    internal void Add(long second, long bytes)
    {
        Advance(second);
        var index = second % _messages.Length;
        _messages[index]++;
        _bytes[index] += bytes;
        PeakMessages = Math.Max(PeakMessages, _messages[index]);
    }

    /// <summary>Calculates the average rates of the latest complete seconds.</summary>
    /// <param name="second">The current second.</param>
    /// <param name="span">The number of seconds to average. The time since the start is used while it is shorter.</param>
    /// <returns>The messages and bytes per second.</returns>
    internal (double Messages, double Bytes) Average(long second, int span)
    {
        Advance(second);
        long messages = 0;
        long bytes = 0;
        var complete = Math.Min(span, second);
        for (var age = 1; age <= complete; age++)
        {
            var index = (second - age) % _messages.Length;
            messages += _messages[index];
            bytes += _bytes[index];
        }

        return complete == 0 ? (0, 0) : ((double)messages / complete, (double)bytes / complete);
    }

    /// <summary>Copies the complete seconds, starting with the oldest.</summary>
    /// <param name="second">The current second.</param>
    /// <returns>The messages and bytes of each second.</returns>
    internal (double[] Messages, double[] Bytes) Read(long second)
    {
        Advance(second);
        var messages = new double[seconds];
        var bytes = new double[seconds];
        for (var index = 0; index < seconds; index++)
        {
            var place = (second + 1 + index) % _messages.Length;
            messages[index] = _messages[place];
            bytes[index] = _bytes[place];
        }

        return (messages, bytes);
    }

    /// <summary>Clears the seconds that passed without messages.</summary>
    /// <param name="second">The current second.</param>
    private void Advance(long second)
    {
        var passed = Math.Min(second - _second, _messages.Length);
        for (var step = 0; step < passed; step++)
        {
            var index = (second - step) % _messages.Length;
            _messages[index] = 0;
            _bytes[index] = 0;
        }

        _second = second;
    }
}
