// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Identifies an open exchange. Packet identifiers are independent for each connection and for each direction.</summary>
/// <param name="Origin">The connection end that observes the packets.</param>
/// <param name="ClientId">The client identifier. It is empty for the Toolkit client, which has only one connection.</param>
/// <param name="Direction">The direction of the first packet.</param>
/// <param name="Request">The name of the first packet.</param>
/// <param name="Identifier">The packet identifier, or zero when the packet type has none.</param>
internal readonly record struct ExchangeKey(MessageOrigin Origin, string ClientId, MqttPacketFlowDirection Direction, string Request, ushort Identifier);
