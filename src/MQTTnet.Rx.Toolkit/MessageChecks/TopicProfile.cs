// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.MessageChecks;

/// <summary>Remembers what the earlier messages of a topic looked like.</summary>
/// <param name="otherSpelling">An earlier topic that differs only in letter case, or null.</param>
internal sealed class TopicProfile(string? otherSpelling)
{
    /// <summary>The number of messages needed to know what is usual on a topic.</summary>
    private const int UsualMessages = 5;

    /// <summary>Stores the number of messages with a payload.</summary>
    private long _count;

    /// <summary>Stores the number of messages with a JSON object or array.</summary>
    private long _jsonCount;

    /// <summary>Stores the number of messages with binary data.</summary>
    private long _binaryCount;

    /// <summary>Stores the sum of the payload sizes.</summary>
    private long _bytes;

    /// <summary>Gets the average payload size, or zero while too few messages are known.</summary>
    internal double AverageSize => _count < UsualMessages ? 0 : (double)_bytes / _count;

    /// <summary>Gets a value indicating whether every earlier message contained JSON.</summary>
    internal bool IsUsuallyJson => _count >= UsualMessages && _jsonCount == _count;

    /// <summary>Gets a value indicating whether every earlier message contained text.</summary>
    internal bool IsUsuallyText => _count >= UsualMessages && _binaryCount == 0;

    /// <summary>Gets an earlier topic that differs only in letter case, or null.</summary>
    internal string? OtherSpelling => otherSpelling;

    /// <summary>Gets or sets a value indicating whether the broker keeps a retained value.</summary>
    internal bool HasRetainedValue { get; set; }

    /// <summary>Remembers a message with a payload.</summary>
    /// <param name="message">The message.</param>
    internal void Add(ReceivedMqttMessage message)
    {
        _count++;
        _bytes += message.PayloadBytes;
        _jsonCount += message.DetectedFormat == PayloadFormat.Json ? 1 : 0;
        _binaryCount += message.DetectedFormat == PayloadFormat.Hex ? 1 : 0;
    }
}
