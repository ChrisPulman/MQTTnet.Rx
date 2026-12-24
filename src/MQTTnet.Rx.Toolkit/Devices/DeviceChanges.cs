// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Contains the changes of the known devices.</summary>
/// <param name="Devices">The key and the description of each changed device. The description is null when the device was removed.</param>
/// <param name="DeviceCount">The number of known devices.</param>
/// <param name="DroppedCount">The number of devices and values that were not stored because of a limit.</param>
internal sealed record DeviceChanges(Dictionary<string, DeviceInfo?> Devices, int DeviceCount, int DroppedCount);
