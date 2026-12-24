// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.MessageChecks;

/// <summary>Describes the checks.</summary>
internal static class IssueKindExtensions
{
    /// <summary>Describes a check.</summary>
    /// <param name="kind">The check.</param>
    extension(IssueKind kind)
    {
        /// <summary>Gets a value indicating whether the check concerns a naming convention, so that MQTT allows the topic.</summary>
        internal bool IsConvention => kind is IssueKind.Whitespace or IssueKind.LeadingSlash or IssueKind.EmptyLevel;

        /// <summary>Gets the name shown to the user.</summary>
        internal string DisplayName => kind switch
        {
            IssueKind.EmptyTopic => "Empty topic",
            IssueKind.WildcardInTopic => "Wildcard in topic",
            IssueKind.DeclaredFormat => "Payload not as declared",
            IssueKind.InvalidText => "Invalid text",
            IssueKind.InvalidJson => "Invalid JSON",
            IssueKind.LargePayload => "Unexpectedly large payload",
            IssueKind.RetainedCommand => "Retained command",
            IssueKind.OutdatedRetained => "Outdated retained value",
            IssueKind.ClearedRetained => "Retained value deleted",
            IssueKind.LetterCase => "Letter case differs",
            IssueKind.Whitespace => "Whitespace in topic",
            IssueKind.LeadingSlash => "Leading slash",
            _ => "Empty topic level",
        };

        /// <summary>Gets the importance.</summary>
        internal IssueSeverity Severity => kind switch
        {
            <= IssueKind.InvalidJson => IssueSeverity.Error,
            IssueKind.ClearedRetained or >= IssueKind.Whitespace => IssueSeverity.Hint,
            _ => IssueSeverity.Warning,
        };
    }

    /// <summary>Extends the checks of the client library.</summary>
    /// <param name="kind">The library check.</param>
    extension(TopicIssueKind kind)
    {
        /// <summary>Gets the matching Toolkit check.</summary>
        /// <returns>The check.</returns>
        internal IssueKind ToIssueKind() => kind switch
        {
            TopicIssueKind.EmptyTopic => IssueKind.EmptyTopic,
            TopicIssueKind.ContainsWildcard => IssueKind.WildcardInTopic,
            TopicIssueKind.ContainsWhitespace => IssueKind.Whitespace,
            TopicIssueKind.LeadingSlash => IssueKind.LeadingSlash,
            TopicIssueKind.ConsecutiveSlash => IssueKind.EmptyLevel,
            _ => IssueKind.DeclaredFormat,
        };
    }
}
