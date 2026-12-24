// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Selects the checks of <see cref="TopicDiagnostics"/>.</summary>
[System.Diagnostics.DebuggerDisplay("TopicDiagnosticsOptions: {IncludeConventions}")]
public sealed record TopicDiagnosticsOptions
{
    /// <summary>Gets the options that report invalid topics and payloads only.</summary>
    public static TopicDiagnosticsOptions Default { get; } = new();

    /// <summary>Gets a value indicating whether to report valid topics that break common naming conventions.</summary>
    /// <remarks>
    /// This adds <see cref="TopicIssueKind.ContainsWhitespace"/>, <see cref="TopicIssueKind.LeadingSlash"/> and
    /// <see cref="TopicIssueKind.ConsecutiveSlash"/>.
    /// </remarks>
    public bool IncludeConventions { get; init; }
}
