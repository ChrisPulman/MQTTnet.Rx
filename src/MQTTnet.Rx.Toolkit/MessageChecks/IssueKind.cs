// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageChecks;

/// <summary>Defines the checks of observed messages.</summary>
internal enum IssueKind
{
    /// <summary>The topic is empty.</summary>
    EmptyTopic = 0,

    /// <summary>The topic of a message contains a wildcard.</summary>
    WildcardInTopic = 1,

    /// <summary>The payload does not match its content type or payload format indicator.</summary>
    DeclaredFormat = 2,

    /// <summary>The payload is not valid UTF-8 or contains control characters, although text is expected.</summary>
    InvalidText = 3,

    /// <summary>The payload is not valid JSON, although JSON is expected.</summary>
    InvalidJson = 4,

    /// <summary>The payload is larger than the limit or much larger than usual.</summary>
    LargePayload = 5,

    /// <summary>A command is retained.</summary>
    RetainedCommand = 6,

    /// <summary>The broker keeps an older value than the one published last.</summary>
    OutdatedRetained = 7,

    /// <summary>A retained value was deleted.</summary>
    ClearedRetained = 8,

    /// <summary>Two topics differ only in upper and lower case.</summary>
    LetterCase = 9,

    /// <summary>The topic contains whitespace.</summary>
    Whitespace = 10,

    /// <summary>The topic starts with a slash.</summary>
    LeadingSlash = 11,

    /// <summary>The topic contains an empty level.</summary>
    EmptyLevel = 12,
}
