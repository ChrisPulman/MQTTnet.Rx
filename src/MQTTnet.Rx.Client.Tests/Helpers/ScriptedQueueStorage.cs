// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Stores queued messages in memory and lets a test delay or fail its operations.</summary>
/// <param name="messages">The messages that are stored at the start.</param>
internal sealed class ScriptedQueueStorage(params ResilientMqttApplicationMessage[] messages) : IResilientMqttClientStorage
{
    /// <summary>Guards the stored messages.</summary>
    private readonly Lock _gate = new();

    /// <summary>The stored messages.</summary>
    private List<ResilientMqttApplicationMessage> _messages = [.. messages];

    /// <summary>The number of save operations.</summary>
    private int _saveCount;

    /// <summary>Gets a task that completes when a load has started.</summary>
    internal TaskCompletionSource LoadStarted { get; } = ResilientClientTestSupport.CreateSignal();

    /// <summary>Gets or sets the task that every load waits for.</summary>
    internal Task LoadGate { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets the callback that runs before each save.</summary>
    internal Action? BeforeSave { get; set; }

    /// <summary>Gets the number of save operations.</summary>
    internal int SaveCount => Volatile.Read(ref _saveCount);

    /// <inheritdoc/>
    public async Task<IList<ResilientMqttApplicationMessage>> LoadQueuedMessagesAsync()
    {
        _ = LoadStarted.TrySetResult();
        await LoadGate;
        lock (_gate)
        {
            return [.. _messages];
        }
    }

    /// <inheritdoc/>
    public Task SaveQueuedMessagesAsync(IList<ResilientMqttApplicationMessage> messages)
    {
        _ = Interlocked.Increment(ref _saveCount);
        BeforeSave?.Invoke();
        lock (_gate)
        {
            _messages = [.. messages];
        }

        return Task.CompletedTask;
    }

    /// <summary>Gets the topics of the stored messages.</summary>
    /// <returns>The topics in queue order.</returns>
    internal string GetTopics()
    {
        lock (_gate)
        {
            return string.Join(',', _messages.ConvertAll(static message => message.ApplicationMessage?.Topic));
        }
    }
}
