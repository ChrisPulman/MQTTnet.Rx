// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Identifies a step of the connection test. The steps run in this order.</summary>
internal enum DiagnosticStage
{
    /// <summary>Finds the addresses of the host.</summary>
    Dns = 0,

    /// <summary>Opens a TCP connection to each address.</summary>
    Tcp = 1,

    /// <summary>Negotiates TLS and checks the server certificate.</summary>
    Tls = 2,

    /// <summary>Upgrades an HTTP connection to a WebSocket.</summary>
    WebSocket = 3,

    /// <summary>Sends CONNECT and reads the broker's answer.</summary>
    Connect = 4,

    /// <summary>Subscribes to the test topic.</summary>
    Subscribe = 5,

    /// <summary>Publishes a message to the test topic and waits until it returns.</summary>
    Publish = 6,
}
