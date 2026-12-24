// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Stores one displayed value with its name.</summary>
/// <param name="Name">The name.</param>
/// <param name="Value">The text of the value.</param>
internal sealed record PacketField(string Name, string Value);
