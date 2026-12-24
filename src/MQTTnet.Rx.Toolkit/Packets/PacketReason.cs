// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Stores the outcome that a control packet reports.</summary>
/// <param name="Name">The reason code names, separated by commas when the packet has several.</param>
/// <param name="Explanation">The outcome in words, including the explanation supplied by the sender.</param>
/// <param name="IsFailure">Whether at least one code reports a failure.</param>
internal sealed record PacketReason(string Name, string Explanation, bool IsFailure);
