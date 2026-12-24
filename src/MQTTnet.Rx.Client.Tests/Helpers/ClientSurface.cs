// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Lists the receivers on which client operations are offered.</summary>
public enum ClientSurface
{
    /// <summary>The operation of a client.</summary>
    Client = 0,

    /// <summary>The asynchronous operation of a client.</summary>
    AsyncClient = 1,

    /// <summary>The operation of a client sequence.</summary>
    Sequence = 2,

    /// <summary>The operation of an asynchronous client sequence.</summary>
    AsyncSequence = 3,

    /// <summary>The operation of a resilient client.</summary>
    Resilient = 4,

    /// <summary>The asynchronous operation of a resilient client.</summary>
    AsyncResilient = 5,

    /// <summary>The operation of a resilient client sequence.</summary>
    ResilientSequence = 6,

    /// <summary>The operation of an asynchronous resilient client sequence.</summary>
    AsyncResilientSequence = 7,
}
