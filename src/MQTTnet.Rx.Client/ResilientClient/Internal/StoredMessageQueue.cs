// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Describes the content of a queue file.</summary>
internal sealed class StoredMessageQueue
{
    /// <summary>The version of the file format.</summary>
    internal const int CurrentVersion = 1;

    /// <summary>Gets the version of the file format.</summary>
    public required int Version { get; init; }

    /// <summary>Gets the messages, oldest first.</summary>
    public required StoredMessage?[] Messages { get; init; }

    /// <summary>Gets a value indicating whether this version of the library can read the content.</summary>
    internal bool IsSupported => Version == CurrentVersion && Array.IndexOf(Messages, null) < 0;

    /// <summary>Describes queued messages.</summary>
    /// <param name="messages">The messages.</param>
    /// <returns>The file content.</returns>
    internal static StoredMessageQueue FromMessages(IList<ResilientMqttApplicationMessage> messages)
    {
        var storedMessages = new StoredMessage[messages.Count];
        for (var index = 0; index < storedMessages.Length; index++)
        {
            storedMessages[index] = StoredMessage.FromMessage(messages[index]);
        }

        return new() { Version = CurrentVersion, Messages = storedMessages };
    }

    /// <summary>Restores the queued messages.</summary>
    /// <returns>The messages, oldest first.</returns>
    internal List<ResilientMqttApplicationMessage> ToMessages()
    {
        List<ResilientMqttApplicationMessage> messages = [];
        foreach (var storedMessage in Messages)
        {
            messages.Add(storedMessage!.ToMessage());
        }

        return messages;
    }
}
