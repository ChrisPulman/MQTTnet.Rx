// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Supplies test data for operations that are offered on several receivers.</summary>
public static class ClientSurfaces
{
    /// <summary>Lists all receivers.</summary>
    /// <returns>The receivers.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IEnumerable<ClientSurface> All() => Enum.GetValues<ClientSurface>();

    /// <summary>Exposes a client as the internal client of a resilient client.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <returns>The resilient client.</returns>
    public static IResilientMqttClient WrapResilient(IMqttClient client)
    {
        var resilient = Substitute.For<IResilientMqttClient>();
        _ = resilient.InternalClient.Returns(client);
        return resilient;
    }
}
