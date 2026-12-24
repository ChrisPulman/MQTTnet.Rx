// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>The part of the history that a view has not read yet.</summary>
/// <param name="Messages">The new messages in the order of arrival.</param>
/// <param name="FirstNumber">The number of the oldest message still kept.</param>
/// <param name="Count">The number of kept messages.</param>
/// <param name="TotalCount">The number of messages observed since the history was cleared, including removed ones.</param>
internal sealed record MessageBatch(IReadOnlyList<StoredMessage> Messages, long FirstNumber, int Count, long TotalCount);
