// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Represents the outcome of one handled MQTT 5 request.</summary>
/// <param name="Request">The request message.</param>
/// <param name="Response">The published response, or <see langword="null"/> when the handler failed.</param>
/// <param name="PublishResult">The broker answer, or <see langword="null"/> when nothing was published.</param>
/// <param name="Error">The failure of the handler or the publication, or <see langword="null"/>.</param>
[System.Diagnostics.DebuggerDisplay("MqttRespondResult: {Request.Topic} {Error}")]
public sealed record MqttRespondResult(
    MqttApplicationMessage Request,
    MqttApplicationMessage? Response,
    MqttClientPublishResult? PublishResult,
    Exception? Error)
{
    /// <summary>Gets a value indicating whether the broker accepted the response.</summary>
    public bool IsSuccess => PublishResult is { IsSuccess: true };
}
