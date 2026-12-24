// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>The state of a replay.</summary>
/// <param name="Sent">The number of published messages.</param>
/// <param name="Failed">The number of messages that could not be published.</param>
/// <param name="Total">The number of messages to publish.</param>
/// <param name="Pause">The time until the next message.</param>
/// <param name="Problem">The latest failure, or an empty text.</param>
internal sealed record ReplayProgress(int Sent, int Failed, int Total, TimeSpan Pause, string Problem)
{
    /// <summary>Gets the state before a replay.</summary>
    internal static ReplayProgress None { get; } = new(0, 0, 0, TimeSpan.Zero, string.Empty);
}
