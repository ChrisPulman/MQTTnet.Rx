// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Formatter;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Defines how a capture is published.</summary>
/// <param name="Speed">Multiplies the original speed. Infinity publishes without pauses.</param>
/// <param name="TopicPrefix">The text added in front of every topic, or an empty text.</param>
/// <param name="KeepsRetain">Whether retained messages are published with the retain flag.</param>
/// <param name="ProtocolVersion">The protocol version of the connection.</param>
internal sealed record ReplayOptions(double Speed, string TopicPrefix, bool KeepsRetain, MqttProtocolVersion ProtocolVersion);
