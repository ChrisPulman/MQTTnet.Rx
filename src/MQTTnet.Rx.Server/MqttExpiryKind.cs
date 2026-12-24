// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Names what a broker removed after its expiry interval.</summary>
public enum MqttExpiryKind
{
    /// <summary>The session of a disconnected client.</summary>
    Session = 0,

    /// <summary>A retained message.</summary>
    RetainedMessage = 1,
}
