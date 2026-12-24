// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Packets;

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Pairs requests with their answers and finds open, slow, repeated and refused exchanges. Members can be used from any thread.</summary>
/// <param name="overlaps">Finds messages that arrive once for each matching subscription.</param>
internal sealed class ExchangeTracker(OverlapDetector overlaps)
{
    /// <summary>The number of open exchanges that are followed.</summary>
    internal const int MaximumOpen = 10_000;

    /// <summary>The text of the quality of service with one answer.</summary>
    private const string AtLeastOnce = "1";

    /// <summary>The text of the quality of service without an answer.</summary>
    private const string AtMostOnce = "0";

    /// <summary>Protects the state.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the ended exchanges for the report.</summary>
    private readonly ExchangeHistory _history = new();

    /// <summary>Stores the open exchanges.</summary>
    private readonly Dictionary<ExchangeKey, PacketExchange> _open = [];

    /// <summary>Stores the number of the latest exchange.</summary>
    private long _lastId;

    /// <summary>Counts requests that were not followed, because too many exchanges were open.</summary>
    private long _ignored;

    /// <summary>Stores the time after which an exchange is slow.</summary>
    private TimeSpan _slowLimit = TimeSpan.FromSeconds(1);

    /// <summary>Changes the time after which an exchange is slow. Ended exchanges keep their result.</summary>
    /// <param name="limit">The time.</param>
    internal void SetSlowLimit(TimeSpan limit)
    {
        lock (_gate)
        {
            _slowLimit = limit;
        }
    }

    /// <summary>Reads a packet.</summary>
    /// <param name="packet">The packet.</param>
    internal void Observe(PacketEntry packet)
    {
        lock (_gate)
        {
            if (packet is { Origin: MessageOrigin.Client, PacketType: MqttControlPacketType.Publish, Direction: MqttPacketFlowDirection.Inbound })
            {
                CheckOverlap(packet);
            }

            if (packet.PacketType == MqttControlPacketType.Disconnect)
            {
                ObserveDisconnect(packet);
            }
            else if (packet is not { PacketType: MqttControlPacketType.Publish, QualityOfService: AtMostOnce } && ExchangeRole.Find(packet.PacketType) is { } role)
            {
                ObserveExchange(packet, role);
            }
        }
    }

    /// <summary>Ends the open exchanges of a connection that has ended.</summary>
    /// <param name="origin">The connection end that observes the packets.</param>
    /// <param name="clientId">The client identifier, or null for all connections.</param>
    /// <param name="time">The time of the end.</param>
    internal void Interrupt(MessageOrigin origin, string? clientId, DateTimeOffset time)
    {
        lock (_gate)
        {
            InterruptConnection(origin, clientId, time);
        }
    }

    /// <summary>Describes the current state.</summary>
    /// <param name="now">The current time.</param>
    /// <returns>The state.</returns>
    internal ExchangeReport CreateReport(DateTimeOffset now)
    {
        lock (_gate)
        {
            foreach (var exchange in _open.Values)
            {
                CheckDuration(exchange, now);
            }

            return _history.CreateReport(_open.Values, now, _ignored);
        }
    }

    /// <summary>Forgets the ended exchanges and the statistics. Open exchanges are followed further.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _ignored = 0;
            _history.Clear(_open.Values);
        }
    }

    /// <summary>Creates the key of an exchange.</summary>
    /// <param name="packet">One of its packets.</param>
    /// <param name="role">The place of the packet in the exchange.</param>
    /// <returns>The key.</returns>
    private static ExchangeKey CreateKey(PacketEntry packet, ExchangeRole role)
    {
        var isInbound = (packet.Direction == MqttPacketFlowDirection.Inbound) != role.IsAnswer;
        return new(
            packet.Origin,
            GetConnection(packet),
            isInbound ? MqttPacketFlowDirection.Inbound : MqttPacketFlowDirection.Outbound,
            role.Request,
            packet.PacketIdentifier.GetValueOrDefault());
    }

    /// <summary>Gets the name of the packet that must follow a packet that was accepted.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The packet name.</returns>
    private static string GetAwaited(PacketEntry packet) => packet.PacketType switch
    {
        MqttControlPacketType.Publish => packet.QualityOfService == AtLeastOnce ? "PUBACK" : "PUBREC",
        MqttControlPacketType.PubRec => "PUBREL",
        MqttControlPacketType.PubRel => "PUBCOMP",
        MqttControlPacketType.PingReq => "PINGRESP",
        MqttControlPacketType.Connect => "CONNACK",
        MqttControlPacketType.Subscribe => "SUBACK",
        _ => "UNSUBACK",
    };

    /// <summary>Gets the identifier of a connection. The client identifier of the Toolkit client can change with the first answer.</summary>
    /// <param name="packet">A packet of the connection.</param>
    /// <returns>The identifier.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string GetConnection(PacketEntry packet) => packet.Origin == MessageOrigin.Client ? string.Empty : packet.ClientId;

    /// <summary>Gets the kind of an exchange.</summary>
    /// <param name="packet">One of its packets.</param>
    /// <returns>The kind.</returns>
    private static ExchangeKind GetKind(PacketEntry packet) => packet.PacketType switch
    {
        MqttControlPacketType.Publish => packet.QualityOfService == AtLeastOnce ? ExchangeKind.MessageQoS1 : ExchangeKind.MessageQoS2,
        MqttControlPacketType.PubAck => ExchangeKind.MessageQoS1,
        >= MqttControlPacketType.PubRec and <= MqttControlPacketType.PubComp => ExchangeKind.MessageQoS2,
        MqttControlPacketType.Subscribe or MqttControlPacketType.SubAck => ExchangeKind.Subscribe,
        MqttControlPacketType.Unsubscribe or MqttControlPacketType.UnsubAck => ExchangeKind.Unsubscribe,
        MqttControlPacketType.PingReq or MqttControlPacketType.PingResp => ExchangeKind.KeepAlive,
        _ => ExchangeKind.Connect,
    };

    /// <summary>Determines whether the end of a connection affects an exchange.</summary>
    /// <param name="key">The key of the exchange.</param>
    /// <param name="clientId">The client identifier of the ended connection.</param>
    /// <returns><see langword="true"/> when the exchange cannot continue.</returns>
    private static bool IsPartOf(in ExchangeKey key, string clientId)
    {
        // A client that takes over an identifier sends CONNECT before the broker ends the old connection.
        var isTakeover = key is { Origin: MessageOrigin.Broker, Request: ExchangeRole.Connect };
        return !isTakeover && string.Equals(key.ClientId, clientId, StringComparison.Ordinal);
    }

    /// <summary>Marks an exchange that takes longer than the limit.</summary>
    /// <param name="exchange">The exchange.</param>
    /// <param name="now">The current time.</param>
    private void CheckDuration(PacketExchange exchange, DateTimeOffset now)
    {
        if (exchange.GetDuration(now) > _slowLimit
            && exchange.AddFinding(ExchangeFindings.Slow, $"It takes longer than the limit of {Diagnostics.DurationText.Format(_slowLimit)}."))
        {
            _history.GetStatistics(exchange).Slow++;
        }
    }

    /// <summary>Lists a message that arrives again because several subscriptions match it.</summary>
    /// <param name="packet">The message.</param>
    private void CheckOverlap(PacketEntry packet)
    {
        if (overlaps.Check(packet) is not { } filters)
        {
            return;
        }

        var exchange = _history.GetOverlap(packet.Topic) ?? _history.AddOverlap(CreateExchange(ExchangeKind.MessageQoS0, packet.Direction, packet));
        exchange.AddStep(packet, string.Empty);
        _ = exchange.AddDuplicate($"The same message arrives more than once, probably because the topic filters {filters} both match.");
        exchange.End(ExchangeState.Completed, packet.Timestamp);
    }

    /// <summary>Counts a repeated packet.</summary>
    /// <param name="exchange">The exchange.</param>
    /// <param name="note">The explanation.</param>
    private void AddDuplicate(PacketExchange exchange, string note)
    {
        if (exchange.AddDuplicate(note))
        {
            _history.GetStatistics(exchange).Repeated++;
        }
    }

    /// <summary>Creates an exchange.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="direction">The direction of the first packet.</param>
    /// <param name="packet">The first observed packet.</param>
    /// <returns>The exchange.</returns>
    private PacketExchange CreateExchange(ExchangeKind kind, MqttPacketFlowDirection direction, PacketEntry packet)
    {
        _lastId++;
        return new(_lastId, kind, direction, packet);
    }

    /// <summary>Stores an exchange that has ended.</summary>
    /// <param name="exchange">The exchange.</param>
    private void Keep(PacketExchange exchange)
    {
        CheckDuration(exchange, exchange.First.Timestamp);
        _history.Add(exchange);
    }

    /// <summary>Reads the end of a connection.</summary>
    /// <param name="packet">The DISCONNECT packet.</param>
    private void ObserveDisconnect(PacketEntry packet)
    {
        InterruptConnection(packet.Origin, GetConnection(packet), packet.Timestamp);
        if (packet.Reason is not { IsFailure: true } reason)
        {
            return;
        }

        var exchange = CreateExchange(ExchangeKind.Disconnect, packet.Direction, packet);
        exchange.AddStep(packet, string.Empty);
        exchange.Refuse(packet, reason);
        _history.Add(exchange);
    }

    /// <summary>Reads a packet that starts, continues or completes an exchange.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="role">Its place in the exchange.</param>
    private void ObserveExchange(PacketEntry packet, ExchangeRole role)
    {
        if (packet.PacketType == MqttControlPacketType.Connect)
        {
            InterruptConnection(packet.Origin, GetConnection(packet), packet.Timestamp);
        }

        var key = CreateKey(packet, role);
        if (_open.TryGetValue(key, out var exchange))
        {
            Continue(key, exchange, packet, role);
        }
        else if (role.IsAnswer)
        {
            AddUnmatched(key.Direction, packet);
        }
        else
        {
            Start(key, packet);
        }
    }

    /// <summary>Lists an answer for which no request is open.</summary>
    /// <param name="direction">The direction of the missing request.</param>
    /// <param name="packet">The answer.</param>
    private void AddUnmatched(MqttPacketFlowDirection direction, PacketEntry packet)
    {
        var exchange = CreateExchange(GetKind(packet), direction, packet);
        exchange.AddStep(packet, string.Empty);
        _ = exchange.AddFinding(ExchangeFindings.Incomplete, $"No open request belongs to this {packet.Name}. The answer was sent twice, or it is too late.");
        exchange.End(ExchangeState.Unmatched, packet.Timestamp);
        Keep(exchange);
    }

    /// <summary>Follows a new exchange.</summary>
    /// <param name="key">The key.</param>
    /// <param name="packet">The first observed packet.</param>
    private void Start(in ExchangeKey key, PacketEntry packet)
    {
        if (_open.Count >= MaximumOpen)
        {
            _ignored++;
            return;
        }

        var exchange = CreateExchange(GetKind(packet), key.Direction, packet);
        exchange.AddStep(packet, GetAwaited(packet));
        if (packet.DuplicateText.Length > 0)
        {
            AddDuplicate(exchange, "The DUP flag shows that the sender repeats an earlier message. The receiver can get it twice.");
        }

        _open.Add(key, exchange);
        _history.GetStatistics(exchange).Open++;
    }

    /// <summary>Adds a packet to an open exchange.</summary>
    /// <param name="key">The key.</param>
    /// <param name="exchange">The exchange.</param>
    /// <param name="packet">The packet.</param>
    /// <param name="role">The place of the packet in the exchange.</param>
    private void Continue(in ExchangeKey key, PacketExchange exchange, PacketEntry packet, ExchangeRole role)
    {
        var isExpected = packet.Name == exchange.Awaited;
        if (!isExpected)
        {
            AddDuplicate(exchange, $"{packet.Name} was sent although {exchange.Awaited} was expected. The sender repeats a packet or uses the packet identifier twice.");
        }

        var isRefused = packet.Reason is { IsFailure: true };
        if (!role.IsLast && !isRefused)
        {
            exchange.AddStep(packet, isExpected ? GetAwaited(packet) : exchange.Awaited);
            return;
        }

        exchange.AddStep(packet, string.Empty);
        if (isRefused)
        {
            exchange.Refuse(packet, packet.Reason!);
        }
        else
        {
            exchange.End(ExchangeState.Completed, packet.Timestamp);
        }

        SubscriptionAnswer.Check(exchange, packet.Packet);
        Close(key, exchange);
    }

    /// <summary>Stops following an exchange that has ended.</summary>
    /// <param name="key">The key.</param>
    /// <param name="exchange">The exchange.</param>
    private void Close(in ExchangeKey key, PacketExchange exchange)
    {
        _ = _open.Remove(key);
        _history.GetStatistics(exchange).Open--;
        Keep(exchange);
    }

    /// <summary>Ends the open exchanges of a connection.</summary>
    /// <param name="origin">The connection end that observes the packets.</param>
    /// <param name="clientId">The client identifier, or null for all connections.</param>
    /// <param name="time">The time of the end.</param>
    private void InterruptConnection(MessageOrigin origin, string? clientId, DateTimeOffset time)
    {
        List<ExchangeKey> keys = [];
        foreach (var key in _open.Keys)
        {
            if (key.Origin == origin && (clientId is null || IsPartOf(key, clientId)))
            {
                keys.Add(key);
            }
        }

        foreach (var key in keys)
        {
            var exchange = _open[key];
            _ = exchange.AddFinding(ExchangeFindings.Incomplete, $"The connection ended before {exchange.Awaited} was sent.");
            if (key.Request == ExchangeRole.Publish)
            {
                _ = exchange.AddFinding(ExchangeFindings.Incomplete, "The message is repeated after the next connection only when the session continues.");
            }

            exchange.End(ExchangeState.Interrupted, time);
            Close(key, exchange);
        }
    }
}
