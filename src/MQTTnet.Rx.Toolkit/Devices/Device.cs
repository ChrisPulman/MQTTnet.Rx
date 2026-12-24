// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Collects what is known about a device. The <see cref="DeviceRegistry"/> protects it from access by several threads.</summary>
/// <param name="key">The unique key.</param>
/// <param name="protocol">The convention with which the device describes itself.</param>
internal sealed class Device(string key, string protocol)
{
    /// <summary>Limits the number of values of one device.</summary>
    internal const int MaximumEntities = 1000;

    /// <summary>Gets the values by their identifier.</summary>
    internal Dictionary<string, DeviceEntity> Entities { get; } = [with(StringComparer.Ordinal)];

    /// <summary>Gets the unique key.</summary>
    internal string Key { get; } = key;

    /// <summary>Gets or sets the time of the latest message.</summary>
    internal DateTimeOffset LastSeen { get; set; }

    /// <summary>Gets or sets the manufacturer, the model and the firmware version.</summary>
    internal string Model { get; set; } = string.Empty;

    /// <summary>Gets or sets the name.</summary>
    internal string Name { get; set; } = key;

    /// <summary>Gets or sets a problem or further information.</summary>
    internal string Note { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the device is reachable.</summary>
    internal DeviceStatus Status { get; set; }

    /// <summary>Creates a copy for display.</summary>
    /// <returns>The copy.</returns>
    internal DeviceInfo ToInfo() => new(Name, protocol, Status, Model, Entities.Count, LastSeen, Note);
}
