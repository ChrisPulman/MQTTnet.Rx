// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Channels;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Restores the retained messages of a broker and records every later state in a store.</summary>
internal sealed class RetainedMessageRecorder : IAsyncDisposable
{
    /// <summary>The messages the broker starts with.</summary>
    private readonly IReadOnlyList<MqttApplicationMessage> _loaded;

    /// <summary>Receives save failures.</summary>
    private readonly IMqttNetLogger _logger;

    /// <summary>The recorded broker.</summary>
    private readonly MqttServer _server;

    /// <summary>Holds the newest state that is not saved yet.</summary>
    private readonly Channel<IReadOnlyList<MqttApplicationMessage>> _states =
        System.Threading.Channels.Channel.CreateBounded<IReadOnlyList<MqttApplicationMessage>>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });

    /// <summary>Keeps the messages between two runs.</summary>
    private readonly IMqttRetainedMessageStore _store;

    /// <summary>Completes after the final state is saved.</summary>
    private readonly Task _writer;

    /// <summary>Initializes a new instance of the <see cref="RetainedMessageRecorder"/> class.</summary>
    /// <param name="server">The recorded broker.</param>
    /// <param name="store">Keeps the messages between two runs.</param>
    /// <param name="logger">Receives save failures.</param>
    /// <param name="loaded">The messages the broker starts with.</param>
    private RetainedMessageRecorder(
        MqttServer server,
        IMqttRetainedMessageStore store,
        IMqttNetLogger logger,
        IReadOnlyList<MqttApplicationMessage> loaded)
    {
        _server = server;
        _store = store;
        _logger = logger;
        _loaded = loaded;
        server.LoadingRetainedMessageAsync += OnLoadingAsync;
        server.RetainedMessageChangedAsync += OnChangedAsync;
        server.RetainedMessagesClearedAsync += OnClearedAsync;
        _writer = SaveStatesAsync();
    }

    /// <summary>Stops recording and waits until the final state is saved.</summary>
    /// <returns>A value task that fails when the final state cannot be saved.</returns>
    public async ValueTask DisposeAsync()
    {
        _server.LoadingRetainedMessageAsync -= OnLoadingAsync;
        _server.RetainedMessageChangedAsync -= OnChangedAsync;
        _server.RetainedMessagesClearedAsync -= OnClearedAsync;
        _ = _states.Writer.TryComplete();
        await _writer.ConfigureAwait(false);
    }

    /// <summary>Loads the stored messages and attaches a recorder to a stopped broker.</summary>
    /// <param name="server">The broker to record.</param>
    /// <param name="store">Keeps the messages between two runs.</param>
    /// <param name="logger">Receives save failures.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    /// <returns>The attached recorder.</returns>
    internal static async ValueTask<RetainedMessageRecorder> AttachAsync(
        MqttServer server,
        IMqttRetainedMessageStore store,
        IMqttNetLogger logger,
        CancellationToken cancellationToken) =>
        new(server, store, logger, await store.LoadAsync(cancellationToken).ConfigureAwait(false));

    /// <summary>Hands the stored messages to the starting broker.</summary>
    /// <param name="eventArgs">Receives the messages.</param>
    /// <returns>A completed task.</returns>
    private Task OnLoadingAsync(LoadingRetainedMessagesEventArgs eventArgs)
    {
        eventArgs.LoadedRetainedMessages = [.. _loaded];
        return Task.CompletedTask;
    }

    /// <summary>Queues the state after a message changed.</summary>
    /// <param name="eventArgs">Holds the complete new state.</param>
    /// <returns>A completed task.</returns>
    private Task OnChangedAsync(RetainedMessageChangedEventArgs eventArgs)
    {
        _ = _states.Writer.TryWrite(eventArgs.StoredRetainedMessages);
        return Task.CompletedTask;
    }

    /// <summary>Queues the empty state.</summary>
    /// <param name="eventArgs">The unused event arguments.</param>
    /// <returns>A completed task.</returns>
    private Task OnClearedAsync(EventArgs eventArgs)
    {
        _ = _states.Writer.TryWrite([]);
        return Task.CompletedTask;
    }

    /// <summary>Saves the queued states until the recorder is disposed.</summary>
    /// <returns>A task that fails when the final state cannot be saved.</returns>
    private async Task SaveStatesAsync()
    {
        IReadOnlyList<MqttApplicationMessage>? unsaved = null;
        while (await _states.Reader.WaitToReadAsync().ConfigureAwait(false))
        {
            while (_states.Reader.TryRead(out var state))
            {
                unsaved = await TrySaveAsync(state).ConfigureAwait(false) ? null : state;
            }
        }

        if (unsaved is not null)
        {
            await _store.SaveAsync(unsaved, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>Saves one state and reports a failure to the logger.</summary>
    /// <param name="state">The complete state.</param>
    /// <returns><see langword="true"/> when the state was saved.</returns>
    private async Task<bool> TrySaveAsync(IReadOnlyList<MqttApplicationMessage> state)
    {
        try
        {
            await _store.SaveAsync(state, CancellationToken.None).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception)
        {
            _logger.Publish(
                MqttNetLogLevel.Error,
                nameof(RetainedMessageRecorder),
                "The retained messages could not be saved. The next change or the shutdown saves them again.",
                [],
                exception);
            return false;
        }
    }
}
