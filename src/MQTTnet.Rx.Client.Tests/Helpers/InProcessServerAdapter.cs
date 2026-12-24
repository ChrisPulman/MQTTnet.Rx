// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Adapter;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Server;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Connects one in-process channel to a broker when the broker starts.</summary>
/// <param name="channel">The channel of the client.</param>
internal sealed class InProcessServerAdapter(IMqttChannelAdapter channel) : IMqttServerAdapter
{
    /// <summary>The running connection.</summary>
    private Task _connection = Task.CompletedTask;

    /// <inheritdoc/>
    public Func<IMqttChannelAdapter, Task>? ClientHandler { get; set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => channel.Dispose();

    /// <inheritdoc/>
    public Task StartAsync(MqttServerOptions options, IMqttNetLogger logger)
    {
        _connection = ClientHandler!(channel);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StopAsync() => _connection.WaitAsync(ServerTestSupport.Timeout);
}
