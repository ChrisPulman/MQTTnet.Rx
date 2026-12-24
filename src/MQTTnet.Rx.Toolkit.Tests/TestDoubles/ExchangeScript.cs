// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Rx.Toolkit.Exchanges;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Packets;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Replays packets into an exchange tracker. Each packet arrives one millisecond after the packet before it.</summary>
internal sealed class ExchangeScript : IDisposable
{
    /// <summary>The time between two packets.</summary>
    internal static readonly TimeSpan Step = TimeSpan.FromMilliseconds(1);

    /// <summary>Reads the packets of the broker.</summary>
    private readonly BrokerPacketReader _broker;

    /// <summary>Reads the packets of the client.</summary>
    private readonly ClientPacketReader _client;

    /// <summary>Initializes a new instance of the <see cref="ExchangeScript"/> class.</summary>
    internal ExchangeScript()
    {
        var factory = new PacketEntryFactory();
        _broker = new(factory);
        _client = new(factory);
        Tracker = new(new(Subscriptions));
    }

    /// <summary>Gets or sets the current time.</summary>
    internal DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

    /// <summary>Gets the subscriptions of the client.</summary>
    internal SubscriptionRegistry Subscriptions { get; } = new();

    /// <summary>Gets the tested tracker.</summary>
    internal ExchangeTracker Tracker { get; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Subscriptions.Dispose();

    /// <summary>Lets the broker receive a packet.</summary>
    /// <param name="packet">The packet.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void BrokerReceives(MqttPacket packet) => ObserveBroker(MqttPacketFlowDirection.Inbound, PacketFactory.ClientId, packet);

    /// <summary>Lets the broker send a packet.</summary>
    /// <param name="packet">The packet.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void BrokerSends(MqttPacket packet) => ObserveBroker(MqttPacketFlowDirection.Outbound, PacketFactory.ClientId, packet);

    /// <summary>Lets the broker observe a packet.</summary>
    /// <param name="direction">The direction seen from the broker.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="packet">The packet.</param>
    internal void ObserveBroker(MqttPacketFlowDirection direction, string clientId, MqttPacket packet)
    {
        Tracker.Observe(_broker.Read(new(Now, direction, clientId, packet)));
        Now += Step;
    }

    /// <summary>Lets the client observe a packet.</summary>
    /// <param name="direction">The direction seen from the client.</param>
    /// <param name="packet">The packet.</param>
    internal void ObserveClient(MqttPacketFlowDirection direction, MqttPacket packet)
    {
        Tracker.Observe(_client.Read(PacketFactory.Encode(Now, direction, MqttProtocolVersion.V500, packet)));
        Now += Step;
    }

    /// <summary>Lists the exchanges.</summary>
    /// <returns>The rows, starting with the newest.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IReadOnlyList<ExchangeRow> GetRows() => Tracker.CreateReport(Now).Rows;

    /// <summary>Subscribes the client to a topic filter.</summary>
    /// <param name="topicFilter">The topic filter.</param>
    /// <param name="resultCode">The answer of the broker.</param>
    internal void Subscribe(string topicFilter, MqttClientSubscribeResultCode resultCode) =>
        _ = Subscriptions.Store(new(topicFilter, Protocol.MqttQualityOfServiceLevel.AtLeastOnce), resultCode);
}
