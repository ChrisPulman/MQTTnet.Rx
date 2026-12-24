// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Selects the listed exchanges.</summary>
/// <param name="Text">The text to find in the topic, the client identifier, the state or the explanation.</param>
/// <param name="Selection">The exchanges to list.</param>
/// <param name="Origin">The observer, or null for both.</param>
internal sealed record ExchangeFilter(string Text, ExchangeSelection Selection, MessageOrigin? Origin)
{
    /// <summary>Gets the filter for open exchanges and problems.</summary>
    internal static ExchangeFilter Default { get; } = new(string.Empty, ExchangeSelection.Findings, null);

    /// <summary>Determines whether an exchange is listed.</summary>
    /// <param name="row">The exchange.</param>
    /// <returns><see langword="true"/> when the exchange matches every condition.</returns>
    internal bool Matches(ExchangeRow row) =>
        IsSelected(row)
        && (Origin is null || Origin == row.First.Origin)
        && (string.IsNullOrWhiteSpace(Text) || ContainsText(row, Text.Trim()));

    /// <summary>Determines whether one of the searched values contains a text.</summary>
    /// <param name="row">The exchange.</param>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when a value contains the text.</returns>
    private static bool ContainsText(ExchangeRow row, string text) =>
        row.First.Topic.Contains(text, StringComparison.OrdinalIgnoreCase)
        || row.First.ClientId.Contains(text, StringComparison.OrdinalIgnoreCase)
        || row.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
        || row.StateText.Contains(text, StringComparison.OrdinalIgnoreCase)
        || row.Explanation.Contains(text, StringComparison.OrdinalIgnoreCase);

    /// <summary>Determines whether an exchange belongs to the selection.</summary>
    /// <param name="row">The exchange.</param>
    /// <returns><see langword="true"/> when the exchange belongs to it.</returns>
    private bool IsSelected(ExchangeRow row) => Selection switch
    {
        ExchangeSelection.Findings => row.IsOpen || row.HasFindings,
        ExchangeSelection.Open => row.IsOpen,
        ExchangeSelection.Slow => (row.Findings & ExchangeFindings.Slow) != 0,
        ExchangeSelection.Duplicate => (row.Findings & ExchangeFindings.Duplicate) != 0,
        ExchangeSelection.Refused => (row.Findings & (ExchangeFindings.Refused | ExchangeFindings.Downgraded)) != 0,
        ExchangeSelection.Incomplete => (row.Findings & ExchangeFindings.Incomplete) != 0,
        _ => true,
    };
}
