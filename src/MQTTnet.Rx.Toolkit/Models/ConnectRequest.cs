// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Describes a connection requested from a Toolkit session.</summary>
/// <param name="Options">The client options.</param>
/// <param name="ReconnectPolicy">The policy applied after the connection is lost, or null to stay disconnected.</param>
internal sealed record ConnectRequest(MqttClientOptions Options, MqttReconnectPolicy? ReconnectPolicy)
{
    /// <summary>Gets the resources used by the options, such as certificates. The session releases them when it no longer needs the connection.</summary>
    public IDisposable? Resources { get; init; }
}
