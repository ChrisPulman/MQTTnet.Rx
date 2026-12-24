// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Defines how the content of a selected message is shown.</summary>
internal enum MessageView
{
    /// <summary>The payload as text.</summary>
    Text = 0,

    /// <summary>The payload as indented JSON.</summary>
    Json = 1,

    /// <summary>The payload bytes with offsets and characters.</summary>
    Hex = 2,

    /// <summary>The payload bytes as base64 text.</summary>
    Base64 = 3,

    /// <summary>The MQTT properties of the message.</summary>
    Properties = 4,
}
