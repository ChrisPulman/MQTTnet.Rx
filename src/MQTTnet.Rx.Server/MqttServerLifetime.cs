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

/// <summary>Coordinates the lifecycle of a shared MQTT server instance.</summary>
/// <param name="factory">Creates the MQTT server instances.</param>
/// <param name="serverOptions">Configures the MQTT server instances.</param>
/// <param name="options">Configures the start and the stop.</param>
internal sealed class MqttServerLifetime(
    MqttServerFactory factory,
    MqttServerOptions serverOptions,
    MqttServerLifetimeOptions options)
{
    /// <summary>Serializes server acquisition and release operations.</summary>
    private readonly LifecycleGate _gate = new();

    /// <summary>The logger of the broker.</summary>
    private readonly IMqttNetLogger _logger = options.Logger ?? factory.DefaultLogger;

    /// <summary>Stores the currently active shared server.</summary>
    private MqttServerInstance? _instance;

    /// <summary>Tracks the number of active server sessions.</summary>
    private int _subscriptionCount;

    /// <summary>Acquires a session for the shared MQTT server.</summary>
    /// <param name="cancellationToken">Cancels acquisition before the server is available.</param>
    /// <returns>A session that releases the server when disposed.</returns>
    internal async Task<MqttServerSession> AcquireAsync(CancellationToken cancellationToken)
    {
        await _gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _instance ??= await StartInstanceAsync(cancellationToken).ConfigureAwait(false);
            _subscriptionCount++;
            return new(_instance.Server, ReleaseAsync);
        }
        finally
        {
            _gate.Exit();
        }
    }

    /// <summary>Creates and starts a server instance.</summary>
    /// <param name="cancellationToken">Cancels loading the retained messages.</param>
    /// <returns>The running instance.</returns>
    private async Task<MqttServerInstance> StartInstanceAsync(CancellationToken cancellationToken)
    {
        var server = options.Adapters is { } adapters
            ? factory.CreateMqttServer(serverOptions, adapters, _logger)
            : factory.CreateMqttServer(serverOptions, _logger);
        var instance = new MqttServerInstance(server, options);
        var started = false;
        try
        {
            await instance.StartAsync(_logger, cancellationToken).ConfigureAwait(false);
            started = true;
            return instance;
        }
        finally
        {
            if (!started)
            {
                await instance.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Releases one server session and stops the server after the final session.</summary>
    /// <returns>A value task that represents the asynchronous release operation.</returns>
    private async ValueTask ReleaseAsync()
    {
        await _gate.EnterAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            _subscriptionCount--;
            if (_subscriptionCount != 0)
            {
                return;
            }

            var instance = _instance!;
            _instance = null;
            await instance.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Exit();
        }
    }
}
