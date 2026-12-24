// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Describes a message that can come from a device.</summary>
/// <param name="Topic">The topic.</param>
/// <param name="Payload">The payload.</param>
/// <param name="IsRetained">Whether the broker stores the message.</param>
/// <param name="Time">The time of the message.</param>
internal sealed record DeviceMessage(string Topic, byte[] Payload, bool IsRetained, DateTimeOffset Time)
{
    /// <summary>Limits the length of a displayed value.</summary>
    private const int MaximumValueLength = 200;

    /// <summary>Gets the levels of the topic.</summary>
    internal string[] Levels => field ??= Topic.Split('/');

    /// <summary>Gets the payload as text.</summary>
    internal string Text => field ??= Encoding.UTF8.GetString(Payload);

    /// <summary>Shortens a text for a table.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, or its start followed by an ellipsis.</returns>
    internal static string Shorten(string text) => text.Length <= MaximumValueLength ? text : $"{text.AsSpan(0, MaximumValueLength)}…";
}
