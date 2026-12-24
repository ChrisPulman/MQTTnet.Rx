// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Toolkit.Packets;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Shows an exchange as it was at one moment.</summary>
internal sealed class ExchangeRow
{
    /// <summary>Initializes a new instance of the <see cref="ExchangeRow"/> class.</summary>
    /// <param name="exchange">The exchange.</param>
    /// <param name="now">The current time, which gives the waiting time of an open exchange.</param>
    internal ExchangeRow(PacketExchange exchange, DateTimeOffset now)
    {
        Id = exchange.Id;
        First = exchange.First;
        Name = ExchangeText.GetName(exchange.Kind);
        DirectionText = ExchangeText.GetDirection(exchange.IsToBroker);
        IsOpen = exchange.State == ExchangeState.Open;
        StateText = ExchangeText.GetState(exchange);
        Duration = exchange.GetDuration(now);
        Findings = exchange.Findings;
        FindingsText = ExchangeText.GetFindings(exchange);
        Explanation = ExchangeText.Explain(exchange);
        Steps = [.. exchange.Steps];
    }

    /// <summary>Gets the number of the exchange.</summary>
    public long Id { get; }

    /// <summary>Gets the first observed packet.</summary>
    public PacketEntry First { get; }

    /// <summary>Gets the name of the exchange.</summary>
    public string Name { get; }

    /// <summary>Gets the side that receives the first packet.</summary>
    public string DirectionText { get; }

    /// <summary>Gets a value indicating whether an answer is missing.</summary>
    public bool IsOpen { get; }

    /// <summary>Gets the state, or the reason code of a refused exchange.</summary>
    public string StateText { get; }

    /// <summary>Gets the time until the last answer, or the waiting time.</summary>
    public TimeSpan Duration { get; }

    /// <summary>Gets the text of <see cref="Duration"/>.</summary>
    public string DurationText => Diagnostics.DurationText.Format(Duration);

    /// <summary>Gets the problems.</summary>
    public ExchangeFindings Findings { get; }

    /// <summary>Gets the text of <see cref="Findings"/>.</summary>
    public string FindingsText { get; }

    /// <summary>Gets the explanation of the state and of the problems.</summary>
    public string Explanation { get; }

    /// <summary>Gets the packets of the exchange.</summary>
    public IReadOnlyList<ExchangeStep> Steps { get; }

    /// <summary>Gets a value indicating whether the exchange has a problem.</summary>
    public bool HasFindings => Findings != ExchangeFindings.None;

    /// <summary>Gets the packet identifier.</summary>
    public string Identifier => First.PacketIdentifier?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
}
