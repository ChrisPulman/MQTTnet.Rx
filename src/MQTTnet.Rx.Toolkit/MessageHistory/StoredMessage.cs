// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>One message of the history or of a capture, with the values shown in the message table.</summary>
/// <param name="number">The position in the order of arrival, starting with one.</param>
/// <param name="observed">The observed message.</param>
internal sealed class StoredMessage(long number, ObservedMessage observed)
{
    /// <summary>The approximate size of the objects of one message without its texts and bytes.</summary>
    private const long BaseBytes = 512;

    /// <summary>Gets the publisher's client identifier, or an empty text when the broker did not pass it on.</summary>
    public string Client => observed.ClientId ?? string.Empty;

    /// <summary>Gets the message content.</summary>
    public ReceivedMqttMessage Message => observed.Message;

    /// <summary>Gets the place where the message was observed.</summary>
    public MessageOrigin Origin => observed.Origin;

    /// <summary>Gets the start of the payload as a single line.</summary>
    public string Preview => field ??= PayloadPreview.Create(observed.Message.Payload);

    /// <summary>Gets the quality of service as its MQTT number.</summary>
    public int QualityOfService => (int)observed.Message.QualityOfService;

    /// <summary>Gets a text that marks a retained message.</summary>
    public string RetainText => observed.Message.Retain ? "Yes" : string.Empty;

    /// <summary>Gets the approximate memory used by the message.</summary>
    internal long EstimatedBytes =>
        BaseBytes + observed.Message.RawPayload.Length + (sizeof(char) * (long)(observed.Message.Payload.Length + observed.Message.Topic.Length));

    /// <summary>Gets the position in the order of arrival.</summary>
    internal long Number => number;
}
