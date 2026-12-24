// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.Logger;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Owns one broker instance and everything that is attached to it.</summary>
/// <param name="server">The owned broker.</param>
/// <param name="options">Configures the start and the stop.</param>
internal sealed class MqttServerInstance(MqttServer server, MqttServerLifetimeOptions options) : IAsyncDisposable
{
    /// <summary>The resource of the caller, once the broker is prepared.</summary>
    private IDisposable? _preparation;

    /// <summary>Records retained messages, when a store is configured.</summary>
    private RetainedMessageRecorder? _recorder;

    /// <summary>Gets the owned broker.</summary>
    internal MqttServer Server => server;

    /// <summary>Stops the broker, then releases what was attached before the start.</summary>
    /// <returns>A value task that represents the asynchronous operation.</returns>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await server.StopAsync(options.StopOptions ?? new()).ConfigureAwait(false);
        }
        finally
        {
            try
            {
                await DetachAsync().ConfigureAwait(false);
            }
            finally
            {
                server.Dispose();
            }
        }
    }

    /// <summary>Restores the retained messages, prepares the broker and starts it.</summary>
    /// <param name="logger">The logger of the broker.</param>
    /// <param name="cancellationToken">Cancels loading the retained messages.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    internal async Task StartAsync(IMqttNetLogger logger, CancellationToken cancellationToken)
    {
        if (options.RetainedMessageStore is { } store)
        {
            _recorder = await RetainedMessageRecorder
                .AttachAsync(server, store, logger, cancellationToken)
                .ConfigureAwait(false);
        }

        _preparation = options.ConfigureBeforeStart?.Invoke(server);
        await server.StartAsync().ConfigureAwait(false);
    }

    /// <summary>Saves the final retained messages and disposes the resource of the caller.</summary>
    /// <returns>A value task that represents the asynchronous operation.</returns>
    private async ValueTask DetachAsync()
    {
        try
        {
            if (_recorder is not null)
            {
                await _recorder.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _preparation?.Dispose();
        }
    }
}
