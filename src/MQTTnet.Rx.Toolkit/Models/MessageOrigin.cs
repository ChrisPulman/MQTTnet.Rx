// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Defines where the Toolkit observed an application message.</summary>
internal enum MessageOrigin
{
    /// <summary>The Toolkit client received the message from its broker.</summary>
    Client = 0,

    /// <summary>The embedded broker received the message from one of its clients.</summary>
    Broker = 1,
}
