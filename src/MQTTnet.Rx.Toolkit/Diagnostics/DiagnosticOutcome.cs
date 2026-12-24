// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Classifies the result of a step of the connection test.</summary>
internal enum DiagnosticOutcome
{
    /// <summary>The step found no problem.</summary>
    Passed = 0,

    /// <summary>The step succeeded, but found something that needs attention.</summary>
    Warning = 1,

    /// <summary>The step failed.</summary>
    Failed = 2,

    /// <summary>The step does not apply or was not reached.</summary>
    Skipped = 3,
}
