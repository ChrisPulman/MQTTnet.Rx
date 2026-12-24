// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Describes whether a device is reachable.</summary>
internal enum DeviceStatus
{
    /// <summary>The device has not reported its state.</summary>
    Unknown = 0,

    /// <summary>The device reported that it is reachable.</summary>
    Online = 1,

    /// <summary>The device or its last will reported that it is not reachable.</summary>
    Offline = 2,
}
