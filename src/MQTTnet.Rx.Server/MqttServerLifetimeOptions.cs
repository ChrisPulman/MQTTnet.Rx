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

/// <summary>Configures how a server factory creates, starts and stops its shared broker.</summary>
[System.Diagnostics.DebuggerDisplay("MqttServerLifetimeOptions: {RetainedMessageStore}")]
public sealed record MqttServerLifetimeOptions
{
    /// <summary>Gets the callback that prepares the broker before it accepts connections.</summary>
    /// <remarks>
    /// The callback runs once for every broker instance. Subscribe to broker events here to observe the first
    /// connection. The returned resource is disposed after the broker stops, or when the broker cannot start.
    /// </remarks>
    public Func<MqttServer, IDisposable>? ConfigureBeforeStart { get; init; }

    /// <summary>Gets the options that stop the broker after its final session, or <see langword="null"/> for the defaults.</summary>
    public MqttServerStopOptions? StopOptions { get; init; }

    /// <summary>Gets the store that keeps retained messages between two runs, or <see langword="null"/> for none.</summary>
    public IMqttRetainedMessageStore? RetainedMessageStore { get; init; }

    /// <summary>Gets the logger of the broker, or <see langword="null"/> for the logger of the MQTTnet factory.</summary>
    public IMqttNetLogger? Logger { get; init; }

    /// <summary>Gets the transport adapters, or <see langword="null"/> for the adapters of the MQTTnet factory.</summary>
    public IEnumerable<IMqttServerAdapter>? Adapters { get; init; }
}
