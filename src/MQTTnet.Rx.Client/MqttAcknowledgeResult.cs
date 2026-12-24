// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Represents the outcome of processing one received message.</summary>
/// <param name="Message">The received message.</param>
/// <param name="IsAcknowledged">
/// Whether the broker received an acknowledgement. This includes a negative acknowledgement of a failed message.
/// </param>
/// <param name="Error">The processing or acknowledgement failure, or <see langword="null"/>.</param>
[System.Diagnostics.DebuggerDisplay("MqttAcknowledgeResult: {IsAcknowledged} {Error}")]
public sealed record MqttAcknowledgeResult(
    MqttApplicationMessageReceivedEventArgs Message,
    bool IsAcknowledged,
    Exception? Error);
