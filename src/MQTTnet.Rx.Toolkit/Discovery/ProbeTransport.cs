// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Identifies how MQTT is transported on a port.</summary>
internal enum ProbeTransport
{
    /// <summary>MQTT over TCP.</summary>
    Tcp = 0,

    /// <summary>MQTT over TLS.</summary>
    Tls = 1,

    /// <summary>MQTT over a WebSocket.</summary>
    WebSocket = 2,

    /// <summary>MQTT over a WebSocket with TLS.</summary>
    SecureWebSocket = 3,
}
