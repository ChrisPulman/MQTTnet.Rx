// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Configures the embedded broker. Two equal values describe the same broker, so starting it again has no effect.</summary>
/// <param name="Port">The TCP port.</param>
/// <param name="Scope">The interfaces the broker listens on.</param>
/// <param name="Configure">Applies further options after the endpoint has been set.</param>
internal sealed record EmbeddedBrokerOptions(
    int Port,
    BrokerBindScope Scope,
    Action<MqttServerOptionsBuilder>? Configure)
{
    /// <summary>Gets the callback that attaches event handlers before the first client can connect.</summary>
    public Action<MqttServer>? Prepare { get; init; }

    /// <summary>Gets the optional settings.</summary>
    public BrokerSettings Settings { get; init; } = new();
}
