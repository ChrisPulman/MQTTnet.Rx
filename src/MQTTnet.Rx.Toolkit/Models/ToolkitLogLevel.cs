// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Defines the importance of a Toolkit log entry.</summary>
internal enum ToolkitLogLevel
{
    /// <summary>A record of a single control packet.</summary>
    Trace = 0,

    /// <summary>A normal state change or a completed operation.</summary>
    Info = 1,

    /// <summary>A condition that needs attention but does not stop an operation.</summary>
    Warning = 2,

    /// <summary>A failed operation.</summary>
    Error = 3,
}
