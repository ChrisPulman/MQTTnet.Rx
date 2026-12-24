// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Defines how far an exchange has come.</summary>
internal enum ExchangeState
{
    /// <summary>An answer is missing.</summary>
    Open = 0,

    /// <summary>The last answer has arrived.</summary>
    Completed = 1,

    /// <summary>The other side has reported a failure.</summary>
    Refused = 2,

    /// <summary>The connection ended before the last answer arrived.</summary>
    Interrupted = 3,

    /// <summary>An answer has arrived for which no request is known.</summary>
    Unmatched = 4,
}
