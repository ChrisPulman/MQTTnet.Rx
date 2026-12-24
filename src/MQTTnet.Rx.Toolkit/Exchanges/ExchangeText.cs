// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Supplies the texts of exchanges.</summary>
internal static class ExchangeText
{
    /// <summary>Gets the name of a kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The name.</returns>
    internal static string GetName(ExchangeKind kind) => kind switch
    {
        ExchangeKind.MessageQoS0 => "Message QoS 0",
        ExchangeKind.MessageQoS1 => "Message QoS 1",
        ExchangeKind.MessageQoS2 => "Message QoS 2",
        ExchangeKind.KeepAlive => "Keep alive",
        _ => kind.ToString(),
    };

    /// <summary>Gets the text of a direction.</summary>
    /// <param name="isToBroker">Whether the client sends the first packet.</param>
    /// <returns>The text.</returns>
    internal static string GetDirection(bool isToBroker) => isToBroker ? "To broker" : "To client";

    /// <summary>Describes the state of an exchange.</summary>
    /// <param name="exchange">The exchange.</param>
    /// <returns>The text.</returns>
    internal static string GetState(PacketExchange exchange) => exchange.State switch
    {
        ExchangeState.Open => $"Waiting for {exchange.Awaited}",
        ExchangeState.Refused => exchange.RefusedBy,
        ExchangeState.Unmatched => "No request",
        _ => exchange.State.ToString(),
    };

    /// <summary>Lists the problems of an exchange.</summary>
    /// <param name="exchange">The exchange.</param>
    /// <returns>The text, which is empty when there is no problem.</returns>
    internal static string GetFindings(PacketExchange exchange)
    {
        if (exchange.Findings == ExchangeFindings.None)
        {
            return string.Empty;
        }

        var text = exchange.Findings.ToString();
        return exchange.Duplicates > 1 ? string.Create(CultureInfo.CurrentCulture, $"{text} ({exchange.Duplicates:N0} repeats)") : text;
    }

    /// <summary>Explains an exchange in sentences.</summary>
    /// <param name="exchange">The exchange.</param>
    /// <returns>The explanation.</returns>
    internal static string Explain(PacketExchange exchange)
    {
        var responder = exchange.IsToBroker ? "broker" : "client";
        List<string> sentences = [.. exchange.Notes];
        if (exchange.State == ExchangeState.Open)
        {
            var sender = exchange.Awaited == "PUBREL" ? "sender of the message" : responder;
            sentences.Insert(0, $"The {sender} has not sent {exchange.Awaited} yet.");
        }
        else if (sentences.Count == 0)
        {
            sentences.Add($"The {responder} accepted the request.");
        }

        return string.Join(Environment.NewLine, sentences);
    }
}
