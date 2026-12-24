// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Describes one finished step of the connection test.</summary>
/// <param name="Stage">The step.</param>
/// <param name="Duration">The time used by the step.</param>
/// <param name="Result">The findings.</param>
internal sealed record DiagnosticStep(DiagnosticStage Stage, TimeSpan Duration, DiagnosticResult Result)
{
    /// <summary>Gets the findings.</summary>
    public string Detail => Result.Detail;

    /// <summary>Gets the duration as text, or an empty string for a skipped step.</summary>
    public string DurationText => Result.Outcome == DiagnosticOutcome.Skipped
        ? string.Empty
        : string.Create(CultureInfo.InvariantCulture, $"{Duration.TotalMilliseconds:0.0} ms");

    /// <summary>Gets a value indicating whether there is a hint.</summary>
    public bool HasHint => Hint.Length != 0;

    /// <summary>Gets what the user can do, or an empty string.</summary>
    public string Hint => Result.Hint;

    /// <summary>Gets a value indicating whether the step failed.</summary>
    public bool IsFailed => Result.Outcome == DiagnosticOutcome.Failed;

    /// <summary>Gets a value indicating whether the step found no problem.</summary>
    public bool IsPassed => Result.Outcome == DiagnosticOutcome.Passed;

    /// <summary>Gets a value indicating whether the step needs attention.</summary>
    public bool IsWarning => Result.Outcome == DiagnosticOutcome.Warning;

    /// <summary>Gets the name of the step.</summary>
    public string Name => GetName(Stage);

    /// <summary>Gets the name of the outcome.</summary>
    public string OutcomeText => Result.Outcome.ToString();

    /// <summary>Gets the displayed name of a step.</summary>
    /// <param name="stage">The step.</param>
    /// <returns>The name.</returns>
    internal static string GetName(DiagnosticStage stage) => stage switch
    {
        DiagnosticStage.Dns => "DNS",
        DiagnosticStage.Tcp => "TCP",
        DiagnosticStage.Tls => "TLS",
        DiagnosticStage.WebSocket => "WebSocket",
        DiagnosticStage.Connect => "MQTT CONNECT",
        DiagnosticStage.Subscribe => "SUBSCRIBE",
        _ => "PUBLISH round trip",
    };

    /// <summary>Formats the step for a report.</summary>
    /// <returns>One line, followed by the hint when there is one.</returns>
    internal string ToReport()
    {
        var duration = DurationText.Length == 0 ? string.Empty : $" ({DurationText})";
        return $"{Name}: {OutcomeText}{duration}. {Detail}{(HasHint ? $"{Environment.NewLine}  Hint: {Hint}" : string.Empty)}";
    }
}
