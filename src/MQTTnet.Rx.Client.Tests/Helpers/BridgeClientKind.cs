// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Selects the MQTT client sequence that a bridge test uses.</summary>
public enum BridgeClientKind
{
    /// <summary>A standard client in an observable sequence.</summary>
    Standard = 0,

    /// <summary>A resilient client in an observable sequence.</summary>
    Resilient = 1,

    /// <summary>A standard client in an asynchronous sequence.</summary>
    AsynchronousStandard = 2,

    /// <summary>A resilient client in an asynchronous sequence.</summary>
    AsynchronousResilient = 3,
}
