// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Contains queued-message operations of the resilient MQTT client.</summary>
internal sealed partial class ResilientMqttClient
{
    /// <summary>Queues a message for publication.</summary>
    /// <param name="applicationMessage">The message.</param>
    /// <returns>A task that completes when the message is queued and stored.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="applicationMessage"/> is <see langword="null"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task EnqueueAsync(MqttApplicationMessage applicationMessage) => EnqueueAsync(applicationMessage, CancellationToken.None);

    /// <summary>Queues a message for publication.</summary>
    /// <param name="applicationMessage">The message.</param>
    /// <returns>A task that completes when the message is queued and stored.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="applicationMessage"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The client was never started.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task EnqueueAsync(ResilientMqttApplicationMessage applicationMessage) => EnqueueAsync(applicationMessage, CancellationToken.None);

    /// <summary>Queues a message for publication.</summary>
    /// <param name="applicationMessage">The message.</param>
    /// <param name="cancellationToken">Cancels the operation until the message is stored.</param>
    /// <returns>A task that completes when the message is queued and stored.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="applicationMessage"/> is <see langword="null"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task EnqueueAsync(MqttApplicationMessage applicationMessage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(applicationMessage);
        return EnqueueAsync(new ResilientMqttApplicationMessage { ApplicationMessage = applicationMessage }, cancellationToken);
    }

    /// <summary>Queues a message for publication.</summary>
    /// <param name="applicationMessage">The message.</param>
    /// <param name="cancellationToken">Cancels the operation until the message is stored.</param>
    /// <returns>A task that completes when the message is queued and stored.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="applicationMessage"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The client was never started.</exception>
    /// <exception cref="ObjectDisposedException">The client is disposed.</exception>
    /// <remarks>When the queue is full, the overflow strategy drops this message or the oldest one. The dropped message
    /// is reported as skipped. An exception of the storage means that the message was not queued.</remarks>
    public async Task EnqueueAsync(ResilientMqttApplicationMessage applicationMessage, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(applicationMessage);

        List<ResilientMqttApplicationMessage> skippedMessages;
        using (await _messageQueueLock.EnterAsync(cancellationToken).ConfigureAwait(false))
        {
            var options = Options ?? throw new InvalidOperationException("call StartAsync before publishing messages");
            MqttTopicValidator.ThrowIfInvalid(applicationMessage.ApplicationMessage);
            skippedMessages = await AddToQueueAsync(applicationMessage, options).ConfigureAwait(false);
        }

        RaisePendingCountChanged();
        await NotifySkippedAsync(skippedMessages, ApplicationMessageSkipReason.QueueFull).ConfigureAwait(false);
    }

    /// <summary>Removes messages from a restored queue until it respects the configured limit.</summary>
    /// <param name="messages">The messages, oldest first.</param>
    /// <param name="options">The client options.</param>
    /// <returns>The removed messages.</returns>
    private static List<ResilientMqttApplicationMessage> TrimQueue(List<ResilientMqttApplicationMessage> messages, ResilientMqttClientOptions options)
    {
        var limit = Math.Max(options.MaxPendingMessages, 0);
        var excess = messages.Count - limit;
        if (excess <= 0)
        {
            return [];
        }

        var start = options.PendingMessagesOverflowStrategy == MqttPendingMessagesOverflowStrategy.DropOldestQueuedMessage ? 0 : limit;
        var skippedMessages = messages.GetRange(start, excess);
        messages.RemoveRange(start, excess);
        return skippedMessages;
    }

    /// <summary>Adds a message and drops messages according to the overflow strategy.</summary>
    /// <param name="message">The message.</param>
    /// <param name="options">The client options.</param>
    /// <returns>The dropped messages.</returns>
    private async Task<List<ResilientMqttApplicationMessage>> AddToQueueAsync(ResilientMqttApplicationMessage message, ResilientMqttClientOptions options)
    {
        var isFull = _messageQueue.Count >= options.MaxPendingMessages;
        if (options.MaxPendingMessages <= 0
            || (isFull && options.PendingMessagesOverflowStrategy == MqttPendingMessagesOverflowStrategy.DropNewMessage))
        {
            _logger.Verbose("Skipping publish of new application message because internal queue is full.");
            return [message];
        }

        message.EnqueuedAt ??= options.TimeProvider.GetUtcNow();
        if (_storageManager is not null)
        {
            // The message counts as queued only after it is stored, so that a caller can repeat a failed call.
            await _storageManager.AddAsync(message).ConfigureAwait(false);
        }

        List<ResilientMqttApplicationMessage> skippedMessages = [];
        while (_messageQueue.Count >= options.MaxPendingMessages && _messageQueue.RemoveOldest() is { } oldest)
        {
            _logger.Verbose("Removed oldest application message from internal queue because it is full.");
            skippedMessages.Add(oldest);
        }

        _messageQueue.Enqueue(message);
        foreach (var skippedMessage in skippedMessages)
        {
            await RemoveStoredMessageAsync(skippedMessage).ConfigureAwait(false);
        }

        return skippedMessages;
    }

    /// <summary>Loads the stored messages and merges them with the messages that were queued without a run.</summary>
    /// <param name="options">The options of the new run.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The messages that exceed the queue limit.</returns>
    /// <remarks>The client keeps its earlier state when the load fails or is canceled.</remarks>
    private async Task<List<ResilientMqttApplicationMessage>> RestoreQueueAsync(ResilientMqttClientOptions options, CancellationToken cancellationToken)
    {
        List<ResilientMqttApplicationMessage> skippedMessages;
        using (await _messageQueueLock.EnterAsync(cancellationToken).ConfigureAwait(false))
        {
            var storageManager = options.Storage is null ? null : new ResilientMqttClientStorageManager(options.Storage);
            List<ResilientMqttApplicationMessage> messages = storageManager is null
                ? []
                : [.. await storageManager.LoadQueuedMessagesAsync().WaitAsync(cancellationToken).ConfigureAwait(false)];
            var loadedCount = messages.Count;
            HashSet<Guid> loadedIds = [.. messages.ConvertAll(static message => message.Id)];
            foreach (var message in _messageQueue.GetSnapshot())
            {
                if (loadedIds.Add(message.Id))
                {
                    messages.Add(message);
                }
            }

            var isChanged = messages.Count != loadedCount;
            skippedMessages = TrimQueue(messages, options);
            if (storageManager is not null && (isChanged || skippedMessages.Count > 0))
            {
                await storageManager.ReplaceAsync(messages).ConfigureAwait(false);
            }

            _storageManager?.Dispose();
            _storageManager = storageManager;
            _messageQueue.Replace(messages);
            Options = options;
        }

        return skippedMessages;
    }

    /// <summary>Removes a message from the in-memory and persistent queues.</summary>
    /// <param name="message">The message to remove.</param>
    /// <returns>A task that represents the asynchronous removal operation.</returns>
    private async Task RemoveQueuedMessageAsync(ResilientMqttApplicationMessage message)
    {
        using (await _messageQueueLock.EnterAsync(CancellationToken.None).ConfigureAwait(false))
        {
            _messageQueue.Remove(message.Id);
            await RemoveStoredMessageAsync(message).ConfigureAwait(false);
        }
    }

    /// <summary>Removes a message from the storage and logs a failure.</summary>
    /// <param name="message">The message.</param>
    /// <returns>A task that completes after the storage was written.</returns>
    /// <remarks>The next successful write repeats a failed removal.</remarks>
    private async Task RemoveStoredMessageAsync(ResilientMqttApplicationMessage message)
    {
        if (_storageManager is null)
        {
            return;
        }

        try
        {
            await _storageManager.RemoveAsync(message).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.Error(exception, "The stored application message ({0}) could not be removed.", message.Id);
        }
    }

    /// <summary>Reports messages that left the queue without a publication attempt.</summary>
    /// <param name="messages">The messages.</param>
    /// <param name="reason">The reason.</param>
    /// <returns>A task that completes after the observers were notified.</returns>
    private async Task NotifySkippedAsync(List<ResilientMqttApplicationMessage> messages, ApplicationMessageSkipReason reason)
    {
        foreach (var message in messages)
        {
            var eventArgs = new ApplicationMessageSkippedEventArgs(message, reason);
            await RaiseAsync(ApplicationMessageSkippedEvent, _applicationMessageSkippedEvent, eventArgs, false).ConfigureAwait(false);
        }
    }
}
