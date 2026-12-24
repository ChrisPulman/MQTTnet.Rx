// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Defines the problems found in an exchange.</summary>
[Flags]
internal enum ExchangeFindings
{
    /// <summary>No problem.</summary>
    None = 0,

    /// <summary>The answer took longer than the configured limit, or is missing for longer.</summary>
    Slow = 1 << 0,

    /// <summary>A packet or a message was seen more than once.</summary>
    Duplicate = 1 << 1,

    /// <summary>The other side has refused the request.</summary>
    Refused = 1 << 2,

    /// <summary>The broker has accepted a subscription with a lower quality of service.</summary>
    Downgraded = 1 << 3,

    /// <summary>The request or its answer is missing.</summary>
    Incomplete = 1 << 4,
}
