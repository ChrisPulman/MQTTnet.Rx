// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Selects what a callback does with its client.</summary>
public enum ResilientCallbackAction
{
    /// <summary>The callback stops the client.</summary>
    Stop = 0,

    /// <summary>The callback disposes the client.</summary>
    Dispose = 1,

    /// <summary>The callback stops the client and starts it again without waiting for that.</summary>
    Restart = 2,
}
