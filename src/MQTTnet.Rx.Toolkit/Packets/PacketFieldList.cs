// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Packets;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Builds the detail rows of one packet. Values that are not present are left out.</summary>
internal sealed class PacketFieldList
{
    /// <summary>The text shown instead of a secret.</summary>
    private const string Mask = "***";

    /// <summary>The parts of property names that announce a secret.</summary>
    private static readonly string[] SecretNames = ["password", "passwd", "secret", "token", "authorization", "apikey", "api-key", "api_key", "credential"];

    /// <summary>Gets the rows.</summary>
    internal List<PacketField> Fields { get; } = [];

    /// <summary>Adds a text.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    internal void Add(string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            Fields.Add(new(name, value));
        }
    }

    /// <summary>Adds a flag, also when it is not set.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Add(string name, bool value) => Add(name, PacketEntry.FormatFlag(value));

    /// <summary>Adds a number unless it is zero, which most MQTT properties use for a missing value.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <param name="unit">The unit, with a leading space when it has one.</param>
    internal void Add(string name, long value, string unit)
    {
        if (value != 0)
        {
            Add(name, string.Create(CultureInfo.InvariantCulture, $"{value:N0}{unit}"));
        }
    }

    /// <summary>Adds binary data as hexadecimal text.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Add(string name, byte[]? value) => Add(name, Convert.ToHexString(value ?? []));

    /// <summary>Adds the outcome of a packet.</summary>
    /// <param name="reason">The outcome.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Add(PacketReason? reason) => Add("Reason", reason?.Explanation);

    /// <summary>Adds the user properties. Values whose name announces a secret are hidden.</summary>
    /// <param name="name">The name of the group.</param>
    /// <param name="properties">The user properties.</param>
    internal void Add(string name, List<MqttUserProperty>? properties)
    {
        foreach (var property in properties ?? [])
        {
            Add($"{name} {property.Name}", IsSecret(property.Name) ? Mask : Encoding.UTF8.GetString(property.ValueBuffer.Span));
        }
    }

    /// <summary>Adds an identifier unless it is zero, which is not a valid identifier.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The identifier.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void AddIdentifier(string name, uint value) => Add(name, value == 0 ? null : value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Adds the note that a packet carries a secret.</summary>
    /// <param name="name">The name.</param>
    /// <param name="isPresent">Whether the packet carries it.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void AddSecret(string name, bool isPresent) => Add(name, isPresent ? Mask : null);

    /// <summary>Determines whether a property name announces a secret.</summary>
    /// <param name="name">The property name.</param>
    /// <returns><see langword="true"/> when the value must be hidden.</returns>
    private static bool IsSecret(string name)
    {
        foreach (var secret in SecretNames)
        {
            if (name.Contains(secret, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
