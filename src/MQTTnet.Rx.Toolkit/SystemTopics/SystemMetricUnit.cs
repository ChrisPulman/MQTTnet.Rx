// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.SystemTopics;

/// <summary>Defines how the number of a broker metric is shown.</summary>
internal enum SystemMetricUnit
{
    /// <summary>A plain number.</summary>
    Count = 0,

    /// <summary>A number of bytes.</summary>
    Bytes = 1,

    /// <summary>A duration in seconds.</summary>
    Seconds = 2,

    /// <summary>A duration in milliseconds.</summary>
    Milliseconds = 3,

    /// <summary>One for a working connection and zero for a broken one.</summary>
    ConnectionState = 4,
}
