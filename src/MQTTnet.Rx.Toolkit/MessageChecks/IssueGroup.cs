// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageChecks;

/// <summary>The messages on one topic that failed the same check.</summary>
/// <param name="Kind">The check.</param>
/// <param name="Topic">The topic.</param>
/// <param name="ClientCount">The number of messages seen by the Toolkit client.</param>
/// <param name="BrokerCount">The number of messages seen by the embedded broker.</param>
/// <param name="FirstSeen">When the first message arrived.</param>
/// <param name="LastSeen">When the newest message arrived.</param>
/// <param name="Detail">Describes the newest problem.</param>
internal sealed record IssueGroup(
    IssueKind Kind,
    string Topic,
    long ClientCount,
    long BrokerCount,
    DateTimeOffset FirstSeen,
    DateTimeOffset LastSeen,
    string Detail)
{
    /// <summary>
    /// Gets the number of messages. A message seen by the client and by the embedded broker is counted once, so the larger number is used.
    /// </summary>
    public long Count => Math.Max(ClientCount, BrokerCount);

    /// <summary>Gets the name of the check.</summary>
    public string KindName => Kind.DisplayName;

    /// <summary>Gets the importance.</summary>
    public IssueSeverity Severity => Kind.Severity;
}
