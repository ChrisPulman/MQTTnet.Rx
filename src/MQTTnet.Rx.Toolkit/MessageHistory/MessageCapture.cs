// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>The messages read from a capture file.</summary>
/// <param name="Name">The file name.</param>
/// <param name="Messages">The messages, starting with the oldest.</param>
/// <param name="SkippedLines">The number of lines that could not be read.</param>
/// <param name="FirstProblem">Describes the first line that could not be read, or an empty text.</param>
/// <param name="IsComplete">Whether the end of the file was reached before the capture used up its memory limit.</param>
internal sealed record MessageCapture(
    string Name,
    IReadOnlyList<StoredMessage> Messages,
    long SkippedLines,
    string FirstProblem,
    bool IsComplete);
