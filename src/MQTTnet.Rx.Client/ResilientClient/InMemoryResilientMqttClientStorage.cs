// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Stores the queue of a resilient client in memory.</summary>
/// <remarks>The queue survives a restart of the client, but not the end of the process.</remarks>
[System.Diagnostics.DebuggerDisplay("InMemoryResilientMqttClientStorage: {Count}")]
public sealed class InMemoryResilientMqttClientStorage : IResilientMqttClientStorage
{
    /// <summary>The stored messages, oldest first.</summary>
    private volatile ResilientMqttApplicationMessage[] _messages = [];

    /// <summary>Gets the number of stored messages.</summary>
    public int Count => _messages.Length;

    /// <summary>Gets the stored messages.</summary>
    /// <returns>A copy of the messages, oldest first.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task<IList<ResilientMqttApplicationMessage>> LoadQueuedMessagesAsync() =>
        Task.FromResult<IList<ResilientMqttApplicationMessage>>([.. _messages]);

    /// <summary>Replaces the stored messages.</summary>
    /// <param name="messages">The messages, oldest first.</param>
    /// <returns>A completed task.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="messages"/> is <see langword="null"/>.</exception>
    public Task SaveQueuedMessagesAsync(IList<ResilientMqttApplicationMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        _messages = [.. messages];
        return Task.CompletedTask;
    }
}
