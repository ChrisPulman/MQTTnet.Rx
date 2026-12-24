// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageChecks;

/// <summary>Defines the importance of an issue.</summary>
internal enum IssueSeverity
{
    /// <summary>A convention or an event that can be intended.</summary>
    Hint = 0,

    /// <summary>A likely configuration mistake.</summary>
    Warning = 1,

    /// <summary>A message that its receivers probably cannot use.</summary>
    Error = 2,
}
