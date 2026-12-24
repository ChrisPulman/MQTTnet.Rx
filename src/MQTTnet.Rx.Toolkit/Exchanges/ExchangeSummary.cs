// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Counts the exchanges of one kind and direction.</summary>
/// <param name="Source">The connection end that observes the packets.</param>
/// <param name="Name">The kind and the direction of the exchanges.</param>
/// <param name="Answered">The number of completed and refused exchanges.</param>
/// <param name="Open">The number of exchanges without a last answer.</param>
/// <param name="Slow">The number of slow exchanges.</param>
/// <param name="Repeated">The number of exchanges with repeated packets.</param>
/// <param name="Refused">The number of refused exchanges.</param>
/// <param name="Incomplete">The number of interrupted exchanges and of answers without a request.</param>
/// <param name="Average">The mean time until the last answer.</param>
/// <param name="Percentile95">The time that 95 % of the latest exchanges do not exceed.</param>
/// <param name="Maximum">The longest time of the latest exchanges.</param>
internal sealed record ExchangeSummary(
    string Source,
    string Name,
    long Answered,
    long Open,
    long Slow,
    long Repeated,
    long Refused,
    long Incomplete,
    string Average,
    string Percentile95,
    string Maximum);
