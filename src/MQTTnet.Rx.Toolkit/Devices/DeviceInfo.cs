// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Describes a device for display.</summary>
/// <param name="Name">The name.</param>
/// <param name="Protocol">The convention with which the device describes itself.</param>
/// <param name="Status">Whether the device is reachable.</param>
/// <param name="Model">The manufacturer, the model and the firmware version, as far as they are known.</param>
/// <param name="EntityCount">The number of values.</param>
/// <param name="LastSeen">The time of the latest message.</param>
/// <param name="Note">A problem or further information, or an empty string.</param>
internal sealed record DeviceInfo(
    string Name,
    string Protocol,
    DeviceStatus Status,
    string Model,
    int EntityCount,
    DateTimeOffset LastSeen,
    string Note);
