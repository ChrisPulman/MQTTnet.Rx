// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Combines the packets of the Toolkit client and of the embedded broker into one sequence of decoded packets.</summary>
internal sealed class PacketFeed : IDisposable
{
    /// <summary>Publishes the packets one at a time.</summary>
    private readonly SerializedSignal<PacketEntry> _packets = new();

    /// <summary>Stores the session subscriptions.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Initializes a new instance of the <see cref="PacketFeed"/> class.</summary>
    /// <param name="session">The observed session.</param>
    internal PacketFeed(IToolkitSession session)
    {
        var factory = new PacketEntryFactory();
        var client = new ClientPacketReader(factory);
        var broker = new BrokerPacketReader(factory);
        _subscriptions.Add(session.ClientPackets.SubscribePrimitives(packet => _packets.OnNext(client.Read(packet))));
        _subscriptions.Add(session.BrokerPackets.SubscribePrimitives(packet => _packets.OnNext(broker.Read(packet))));
    }

    /// <summary>Gets the packets on the threads that observe them.</summary>
    internal IObservable<PacketEntry> Packets => _packets;

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscriptions.Dispose();
        _packets.OnCompleted();
        _packets.Dispose();
    }
}
