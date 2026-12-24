// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageChecks;

/// <summary>All issues at the time of a reading.</summary>
/// <param name="Groups">The issues in the order of their first message. An unchanged issue is the same object as in the previous report.</param>
/// <param name="UnlistedCount">The number of findings that are not listed, because the list is full.</param>
internal sealed record IssueReport(IReadOnlyList<IssueGroup> Groups, long UnlistedCount);
