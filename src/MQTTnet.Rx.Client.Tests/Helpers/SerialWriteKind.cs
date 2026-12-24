// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Selects the serial-port write operation that a bridge test uses.</summary>
public enum SerialWriteKind
{
    /// <summary>Writes converted lines.</summary>
    Line = 0,

    /// <summary>Writes converted text.</summary>
    Text = 1,

    /// <summary>Writes converted bytes.</summary>
    Bytes = 2,

    /// <summary>Writes the payload bytes without conversion.</summary>
    Payload = 3,
}
