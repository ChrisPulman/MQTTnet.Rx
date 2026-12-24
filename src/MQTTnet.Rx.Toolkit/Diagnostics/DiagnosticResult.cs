// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Stores what a step of the connection test found.</summary>
/// <param name="Outcome">The classification.</param>
/// <param name="Detail">The findings.</param>
/// <param name="Hint">What the user can do, or an empty string.</param>
internal sealed record DiagnosticResult(DiagnosticOutcome Outcome, string Detail, string Hint)
{
    /// <summary>Creates the result of a step that failed.</summary>
    /// <param name="detail">The findings.</param>
    /// <param name="hint">What the user can do.</param>
    /// <returns>The result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static DiagnosticResult Failed(string detail, string hint) => new(DiagnosticOutcome.Failed, detail, hint);

    /// <summary>Creates the result of a step without problems.</summary>
    /// <param name="detail">The findings.</param>
    /// <returns>The result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static DiagnosticResult Passed(string detail) => new(DiagnosticOutcome.Passed, detail, string.Empty);

    /// <summary>Creates the result of a step that was not needed.</summary>
    /// <param name="detail">The reason.</param>
    /// <returns>The result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static DiagnosticResult Skipped(string detail) => new(DiagnosticOutcome.Skipped, detail, string.Empty);

    /// <summary>Creates the result of a step that needs attention.</summary>
    /// <param name="detail">The findings.</param>
    /// <param name="hint">What the user can do.</param>
    /// <returns>The result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static DiagnosticResult Warning(string detail, string hint) => new(DiagnosticOutcome.Warning, detail, hint);
}
