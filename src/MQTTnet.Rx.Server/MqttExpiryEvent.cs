// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Reports a session or a retained message that was removed after its expiry interval.</summary>
/// <param name="Kind">What was removed.</param>
/// <param name="Name">The client identifier of the session or the topic of the retained message.</param>
[System.Diagnostics.DebuggerDisplay("MqttExpiryEvent: {ToString(),nq}")]
public sealed record MqttExpiryEvent(MqttExpiryKind Kind, string Name);
