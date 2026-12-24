// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>The field names of a capture. Each line of the file is a JSON object with the values of one message.</summary>
internal static class CaptureFields
{
    /// <summary>The time of arrival in ISO 8601 format.</summary>
    internal const string Time = "time";

    /// <summary>The place where the message was observed: <c>client</c> or <c>broker</c>.</summary>
    internal const string Origin = "origin";

    /// <summary>The publisher's client identifier.</summary>
    internal const string Client = "client";

    /// <summary>The topic.</summary>
    internal const string Topic = "topic";

    /// <summary>The quality of service as its MQTT number.</summary>
    internal const string QualityOfService = "qos";

    /// <summary>The retain flag.</summary>
    internal const string Retain = "retain";

    /// <summary>Marks a repeated delivery.</summary>
    internal const string Duplicate = "dup";

    /// <summary>The payload of a text message.</summary>
    internal const string Payload = "payload";

    /// <summary>The payload of a binary message as base64 text.</summary>
    internal const string BinaryPayload = "payloadBase64";

    /// <summary>The content type.</summary>
    internal const string ContentType = "contentType";

    /// <summary>The payload format indicator as its MQTT number.</summary>
    internal const string FormatIndicator = "payloadFormatIndicator";

    /// <summary>The response topic.</summary>
    internal const string ResponseTopic = "responseTopic";

    /// <summary>The correlation data as base64 text.</summary>
    internal const string CorrelationData = "correlationData";

    /// <summary>The message expiry interval in seconds.</summary>
    internal const string ExpiryInterval = "messageExpiryInterval";

    /// <summary>The user properties as an array of names and values.</summary>
    internal const string UserProperties = "userProperties";

    /// <summary>The name of a user property.</summary>
    internal const string Name = "name";

    /// <summary>The value of a user property.</summary>
    internal const string Value = "value";
}
