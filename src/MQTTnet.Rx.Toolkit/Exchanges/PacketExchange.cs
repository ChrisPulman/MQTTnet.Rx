// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Packets;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Collects the packets of one exchange. The tracker that owns it serializes all access.</summary>
/// <param name="id">The number of the exchange.</param>
/// <param name="kind">The purpose of the exchange.</param>
/// <param name="direction">The direction of the first packet, seen from the observer.</param>
/// <param name="first">The first observed packet.</param>
internal sealed class PacketExchange(long id, ExchangeKind kind, MqttPacketFlowDirection direction, PacketEntry first)
{
    /// <summary>The number of listed packets, because a message can be repeated without end.</summary>
    private const int MaximumSteps = 20;

    /// <summary>The number of listed notes.</summary>
    private const int MaximumNotes = 10;

    /// <summary>Stores the explanations collected so far.</summary>
    private readonly List<string> _notes = [];

    /// <summary>Stores the first packets.</summary>
    private readonly List<ExchangeStep> _steps = [];

    /// <summary>Gets the number of the exchange.</summary>
    internal long Id { get; } = id;

    /// <summary>Gets the purpose of the exchange.</summary>
    internal ExchangeKind Kind { get; } = kind;

    /// <summary>Gets the direction of the first packet, seen from the observer.</summary>
    internal MqttPacketFlowDirection Direction { get; } = direction;

    /// <summary>Gets the first observed packet.</summary>
    internal PacketEntry First { get; } = first;

    /// <summary>Gets a value indicating whether the client sends the first packet.</summary>
    internal bool IsToBroker => (First.Origin == MessageOrigin.Client) == (Direction == MqttPacketFlowDirection.Outbound);

    /// <summary>Gets the time of the last answer, or null while the exchange is open.</summary>
    internal DateTimeOffset? EndedAt { get; private set; }

    /// <summary>Gets the state.</summary>
    internal ExchangeState State { get; private set; }

    /// <summary>Gets the problems.</summary>
    internal ExchangeFindings Findings { get; private set; }

    /// <summary>Gets the number of repeated packets or messages.</summary>
    internal int Duplicates { get; private set; }

    /// <summary>Gets the name of the packet that must follow, or an empty text.</summary>
    internal string Awaited { get; private set; } = string.Empty;

    /// <summary>Gets the reason code names of a refused exchange, or an empty text.</summary>
    internal string RefusedBy { get; private set; } = string.Empty;

    /// <summary>Gets the explanations.</summary>
    internal IReadOnlyList<string> Notes => _notes;

    /// <summary>Gets the first packets.</summary>
    internal IReadOnlyList<ExchangeStep> Steps => _steps;

    /// <summary>Gets the time between the first packet and the last answer, or the time given for an open exchange.</summary>
    /// <param name="now">The current time.</param>
    /// <returns>The duration.</returns>
    internal TimeSpan GetDuration(DateTimeOffset now)
    {
        var duration = (EndedAt ?? now) - First.Timestamp;
        return duration > TimeSpan.Zero ? duration : TimeSpan.Zero;
    }

    /// <summary>Adds an observed packet to the list.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="awaited">The name of the packet that must follow, or an empty text.</param>
    internal void AddStep(PacketEntry packet, string awaited)
    {
        Awaited = awaited;
        if (_steps.Count >= MaximumSteps)
        {
            return;
        }

        var repeated = packet.DuplicateText.Length == 0 ? string.Empty : " with the DUP flag";
        var reason = packet.ReasonText.Length == 0 ? string.Empty : $", {packet.ReasonText}";
        var sender = IsSentByClient(packet) ? "client" : "broker";
        _steps.Add(new($"+{DurationText.Format(packet.Timestamp - First.Timestamp)}", $"{packet.Name}{repeated} from the {sender}{reason}"));
    }

    /// <summary>Adds a problem.</summary>
    /// <param name="finding">The problem.</param>
    /// <param name="note">The explanation. A repeated explanation is listed once.</param>
    /// <returns><see langword="true"/> when the exchange did not have the problem before.</returns>
    internal bool AddFinding(ExchangeFindings finding, string note)
    {
        var isNew = (Findings & finding) == 0;
        Findings |= finding;
        if (_notes.Count < MaximumNotes && !_notes.Contains(note))
        {
            _notes.Add(note);
        }

        return isNew;
    }

    /// <summary>Counts a repeated packet or message.</summary>
    /// <param name="note">The explanation.</param>
    /// <returns><see langword="true"/> when the first repetition was found.</returns>
    internal bool AddDuplicate(string note)
    {
        Duplicates++;
        return AddFinding(ExchangeFindings.Duplicate, note);
    }

    /// <summary>Ends the exchange.</summary>
    /// <param name="state">The final state.</param>
    /// <param name="time">The time of the end.</param>
    internal void End(ExchangeState state, DateTimeOffset time)
    {
        State = state;
        EndedAt = time;
    }

    /// <summary>Ends the exchange because the other side reports a failure.</summary>
    /// <param name="packet">The packet with the reason code.</param>
    /// <param name="reason">The reason.</param>
    internal void Refuse(PacketEntry packet, PacketReason reason)
    {
        RefusedBy = reason.Name;
        _ = AddFinding(ExchangeFindings.Refused, $"{packet.Name} reports a failure. {reason.Explanation}.");
        End(ExchangeState.Refused, packet.Timestamp);
    }

    /// <summary>Determines whether the client has sent a packet.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns><see langword="false"/> when the broker has sent it.</returns>
    private static bool IsSentByClient(PacketEntry packet) =>
        (packet.Origin == MessageOrigin.Client) == (packet.Direction == MqttPacketFlowDirection.Outbound);
}
