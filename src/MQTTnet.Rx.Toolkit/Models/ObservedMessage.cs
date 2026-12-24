// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Combines a message with the place where it was observed and its publisher.</summary>
/// <param name="Message">The message snapshot.</param>
/// <param name="Origin">The place where the message was observed.</param>
/// <param name="ClientId">The publisher's client identifier, or null for a message received by the Toolkit client, because MQTT does not forward it.</param>
/// <param name="UserName">The publisher's user name, when the embedded broker knows it.</param>
internal sealed record ObservedMessage(
    ReceivedMqttMessage Message,
    MessageOrigin Origin,
    string? ClientId,
    string? UserName);
