// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Describes one MQTT 5 user property in a queue file.</summary>
internal sealed class StoredUserProperty
{
    /// <summary>Gets the name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the UTF-8 bytes of the value.</summary>
    public byte[]? Value { get; init; }

    /// <summary>Describes a user property.</summary>
    /// <param name="property">The user property.</param>
    /// <returns>The description.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static StoredUserProperty FromProperty(MqttUserProperty property) =>
        new() { Name = property.Name, Value = property.ValueBuffer.ToArray() };

    /// <summary>Restores the user property.</summary>
    /// <returns>The user property.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal MqttUserProperty ToProperty() => new(Name, Value ?? ReadOnlyMemory<byte>.Empty);
}
