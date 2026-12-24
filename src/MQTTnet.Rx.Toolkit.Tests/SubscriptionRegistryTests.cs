// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the list of requested subscriptions and the inbound topic aliases.</summary>
public sealed class SubscriptionRegistryTests
{
    /// <summary>The first filter.</summary>
    private const string First = "plant/#";

    /// <summary>The second filter.</summary>
    private const string Second = "plant/value";

    /// <summary>The number of entries, changes or messages in a test.</summary>
    private const int PairCount = 2;

    /// <summary>Checks that entries keep their order and are replaced and removed by filter.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EntriesAreIdentifiedByFilterAsync()
    {
        using var registry = new SubscriptionRegistry();
        using var changes = new Recording<IReadOnlyList<SubscriptionEntry>>(registry.Changes);
        _ = registry.Store(new(First, MqttQualityOfServiceLevel.AtMostOnce), MqttClientSubscribeResultCode.GrantedQoS0);
        _ = registry.Store(new(Second, MqttQualityOfServiceLevel.AtMostOnce), MqttClientSubscribeResultCode.GrantedQoS0);
        var replaced = registry.Store(new(First, MqttQualityOfServiceLevel.AtLeastOnce), MqttClientSubscribeResultCode.NotAuthorized);
        await Assert.That(replaced.State).IsEqualTo(SubscriptionState.Refused);
        await Assert.That(replaced.ResultCode).IsEqualTo(MqttClientSubscribeResultCode.NotAuthorized);
        await Assert.That(registry.Entries).Count().IsEqualTo(PairCount);
        await Assert.That(registry.Entries[0]).IsSameReferenceAs(replaced);
        registry.Remove("unknown");
        var count = changes.Items.Length;
        registry.Remove(First);
        await Assert.That(registry.Entries[0].Request.TopicFilter).IsEqualTo(Second);
        registry.Clear();
        registry.Clear();
        await Assert.That(registry.Entries).IsEmpty();
        await Assert.That(changes.Items.Length).IsEqualTo(count + PairCount);
    }

    /// <summary>Checks that messages are counted for every matching filter.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MessagesAreCountedPerFilterAsync()
    {
        using var registry = new SubscriptionRegistry();
        var all = registry.Store(new(First, MqttQualityOfServiceLevel.AtMostOnce), MqttClientSubscribeResultCode.GrantedQoS0);
        var one = registry.Store(new(Second, MqttQualityOfServiceLevel.AtMostOnce), MqttClientSubscribeResultCode.GrantedQoS0);
        registry.CountMessage(Second);
        registry.CountMessage("plant/other");
        await Assert.That(all.MatchedMessages).IsEqualTo(PairCount);
        await Assert.That(one.MatchedMessages).IsEqualTo(1L);
    }

    /// <summary>Checks that aliases are resolved until the connection ends.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TopicAliasesEndWithConnectionAsync()
    {
        const ushort alias = 3;
        var map = new InboundTopicAliasMap();
        await Assert.That(map.TryResolve(0, Second, out var plain)).IsTrue();
        await Assert.That(plain).IsEqualTo(Second);
        await Assert.That(map.TryResolve(alias, Second, out _)).IsTrue();
        await Assert.That(map.TryResolve(alias, string.Empty, out var resolved)).IsTrue();
        await Assert.That(resolved).IsEqualTo(Second);
        map.Reset();
        await Assert.That(map.TryResolve(alias, string.Empty, out var unknown)).IsFalse();
        await Assert.That(unknown).IsEmpty();
    }
}
