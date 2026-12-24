// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Specifies the least important MQTTnet message that is written to the log. The order matches the levels of MQTTnet.</summary>
internal enum LibraryLogLevel
{
    /// <summary>Every message, including one for each packet.</summary>
    Verbose = 0,

    /// <summary>Messages about normal events, and everything more important.</summary>
    Information = 1,

    /// <summary>Warnings and errors.</summary>
    Warning = 2,

    /// <summary>Only errors.</summary>
    Error = 3,

    /// <summary>No message.</summary>
    Off = 4,
}
