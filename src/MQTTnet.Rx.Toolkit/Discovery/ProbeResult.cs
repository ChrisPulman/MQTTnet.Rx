// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Stores the result of checking one port.</summary>
/// <param name="IsOpen">Whether the port accepts connections.</param>
/// <param name="Broker">The broker, or null when the port did not answer as one.</param>
internal sealed record ProbeResult(bool IsOpen, DiscoveredBroker? Broker);
