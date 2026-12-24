// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Represents an operation that the broker would refuse.</summary>
/// <param name="Capability">The capability that the broker lacks.</param>
/// <param name="Detail">The description of the conflict.</param>
[System.Diagnostics.DebuggerDisplay("MqttCapabilityViolation: {Capability} {Detail}")]
public sealed record MqttCapabilityViolation(MqttServerCapability Capability, string Detail);
