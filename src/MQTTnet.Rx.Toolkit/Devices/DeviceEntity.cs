// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Describes a value, a sensor or an actuator of a device.</summary>
/// <param name="Id">The identifier inside the device.</param>
/// <param name="Name">The displayed name.</param>
/// <param name="Kind">The kind or the data type.</param>
/// <param name="Unit">The unit, or an empty string.</param>
/// <param name="Topic">The topic that carries the value.</param>
/// <param name="Value">The latest value, or an empty string.</param>
internal sealed record DeviceEntity(string Id, string Name, string Kind, string Unit, string Topic, string Value);
