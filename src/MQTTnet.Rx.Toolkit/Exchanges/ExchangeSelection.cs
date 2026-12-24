// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Defines which exchanges are listed.</summary>
internal enum ExchangeSelection
{
    /// <summary>The open exchanges and those with a problem.</summary>
    Findings = 0,

    /// <summary>Every exchange.</summary>
    All = 1,

    /// <summary>The exchanges without a last answer.</summary>
    Open = 2,

    /// <summary>The slow exchanges.</summary>
    Slow = 3,

    /// <summary>The exchanges with repeated packets or messages.</summary>
    Duplicate = 4,

    /// <summary>The refused requests and the subscriptions with a lower quality of service.</summary>
    Refused = 5,

    /// <summary>The interrupted exchanges and the answers without a request.</summary>
    Incomplete = 6,
}
