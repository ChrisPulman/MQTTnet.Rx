// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Shows the state of all exchanges at one moment.</summary>
/// <param name="Rows">The listed exchanges, starting with the newest.</param>
/// <param name="Summaries">The numbers of each kind and direction.</param>
/// <param name="Open">The number of open exchanges, including those that are not listed.</param>
/// <param name="Removed">The number of exchanges with findings that were removed to make room for newer ones.</param>
/// <param name="Ignored">The number of requests that were not followed, because too many exchanges were open.</param>
internal sealed record ExchangeReport(IReadOnlyList<ExchangeRow> Rows, IReadOnlyList<ExchangeSummary> Summaries, int Open, long Removed, long Ignored);
