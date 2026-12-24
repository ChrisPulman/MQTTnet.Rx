// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Keeps the newest messages up to a number and a size. All members can be used from any thread.</summary>
/// <param name="maximumBytes">The approximate memory that the messages may use.</param>
internal sealed class MessageStore(long maximumBytes)
{
    /// <summary>The number of messages kept unless the user changes it.</summary>
    internal const int DefaultCapacity = 10_000;

    /// <summary>The largest number of messages that the user can choose.</summary>
    internal const int MaximumCapacity = 100_000;

    /// <summary>The approximate memory limit used by the application.</summary>
    internal const long DefaultMaximumBytes = 64L * 1024 * 1024;

    /// <summary>Protects the messages and the counters.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the messages, starting with the oldest.</summary>
    private readonly Queue<StoredMessage> _messages = [];

    /// <summary>Stores the approximate memory used by the messages.</summary>
    private long _bytes;

    /// <summary>Stores the number of the newest message.</summary>
    private long _lastNumber;

    /// <summary>Stores the number of the last message before the history was cleared.</summary>
    private long _clearedNumber;

    /// <summary>Gets or sets the largest number of messages. A smaller value removes the oldest messages at once.</summary>
    internal int Capacity
    {
        get
        {
            lock (_gate)
            {
                return field;
            }
        }

        set
        {
            lock (_gate)
            {
                field = value;
                Trim(value);
            }
        }
    } = DefaultCapacity;

    /// <summary>Stores a message and removes the oldest ones when a limit is reached. The newest message is always kept.</summary>
    /// <param name="message">The observed message.</param>
    internal void Add(ObservedMessage message)
    {
        lock (_gate)
        {
            _lastNumber++;
            var stored = new StoredMessage(_lastNumber, message);
            _messages.Enqueue(stored);
            _bytes += stored.EstimatedBytes;
            Trim(Capacity);
        }
    }

    /// <summary>Removes every message and starts to count again.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _messages.Clear();
            _bytes = 0;
            _clearedNumber = _lastNumber;
        }
    }

    /// <summary>Reads the messages that arrived after a known message.</summary>
    /// <param name="number">The number of the known message, or zero to read everything.</param>
    /// <returns>The new messages and the state of the history.</returns>
    internal MessageBatch ReadAfter(long number)
    {
        lock (_gate)
        {
            List<StoredMessage> messages = [];
            foreach (var message in _messages)
            {
                if (message.Number > number)
                {
                    messages.Add(message);
                }
            }

            return new(messages, _lastNumber - _messages.Count + 1, _messages.Count, _lastNumber - _clearedNumber);
        }
    }

    /// <summary>Removes the oldest messages while a limit is exceeded.</summary>
    /// <param name="capacity">The largest number of messages.</param>
    private void Trim(int capacity)
    {
        while (_messages.Count > capacity || (_bytes > maximumBytes && _messages.Count > 1))
        {
            _bytes -= _messages.Dequeue().EstimatedBytes;
        }
    }
}
