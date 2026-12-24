// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>The text of a message view.</summary>
/// <param name="Text">The content.</param>
/// <param name="Note">Explains a problem or a shortened content, or an empty text.</param>
internal sealed record MessageContent(string Text, string Note);
