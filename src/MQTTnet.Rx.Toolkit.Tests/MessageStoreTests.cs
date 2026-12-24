// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the limits of the message history and the conditions of its filter.</summary>
public sealed class MessageStoreTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The number of messages before the memory limit is reached.</summary>
    private const int ObservedPair = 2;

    /// <summary>Checks that the oldest messages are removed and that the total stays correct.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OldestMessagesAreRemovedAsync()
    {
        const int capacity = 3;
        const int received = 5;
        var store = new MessageStore(MessageStore.DefaultMaximumBytes) { Capacity = capacity };
        for (var number = 1; number <= received; number++)
        {
            store.Add(MessageSamples.Observe(Topic, $"{number}"));
        }

        var batch = store.ReadAfter(0);
        await Assert.That(GetPayloads(batch)).IsEquivalentTo(["3", "4", "5"]);
        await Assert.That(batch.FirstNumber).IsEqualTo(capacity);
        await Assert.That(batch.Count).IsEqualTo(capacity);
        await Assert.That(batch.TotalCount).IsEqualTo(received);
        await Assert.That(GetPayloads(store.ReadAfter(received - 1))).IsEquivalentTo(["5"]);
        store.Capacity = 1;
        await Assert.That(store.Capacity).IsEqualTo(1);
        await Assert.That(GetPayloads(store.ReadAfter(0))).IsEquivalentTo(["5"]);
        store.Clear();
        batch = store.ReadAfter(0);
        await Assert.That(batch.Messages).IsEmpty();
        await Assert.That(batch.TotalCount).IsEqualTo(0);
        store.Add(MessageSamples.Observe(Topic, "6"));
        batch = store.ReadAfter(received);
        await Assert.That(GetPayloads(batch)).IsEquivalentTo(["6"]);
        await Assert.That(batch.TotalCount).IsEqualTo(1);
    }

    /// <summary>Checks that large payloads cannot fill the memory and that the newest message is always kept.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MemoryLimitRemovesMessagesAsync()
    {
        const int limit = 5_000;
        var store = new MessageStore(limit);
        await Assert.That(store.Capacity).IsEqualTo(MessageStore.DefaultCapacity);
        store.Add(MessageSamples.Observe(Topic, "small"));
        store.Add(MessageSamples.Observe(Topic, "small"));
        await Assert.That(store.ReadAfter(0).Count).IsEqualTo(ObservedPair);
        store.Add(MessageSamples.Observe(Topic, new('x', limit)));
        await Assert.That(store.ReadAfter(0).Count).IsEqualTo(1);
        await Assert.That(store.ReadAfter(0).Messages[0].Message.PayloadBytes).IsEqualTo(limit);
    }

    /// <summary>Checks that every condition of a filter must be met.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FilterCombinesConditionsAsync()
    {
        var message = new StoredMessage(1, MessageSamples.FromBroker(MessageSamples.Create(Topic, "RUNNING"u8.ToArray(), static value =>
        {
            value.QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce;
            value.Retain = true;
        })));
        var filter = new MessageFilter(new TopicPattern("plant/+"), "running", "PRESS", MqttQualityOfServiceLevel.AtLeastOnce, true, MessageOrigin.Broker);
        await Assert.That(MessageFilter.None.Matches(message)).IsTrue();
        await Assert.That(filter.Matches(message)).IsTrue();
        await Assert.That((filter with { Topic = new("other") }).Matches(message)).IsFalse();
        await Assert.That((filter with { Text = "stopped" }).Matches(message)).IsFalse();
        await Assert.That((filter with { Client = "press-8" }).Matches(message)).IsFalse();
        await Assert.That((filter with { QualityOfService = MqttQualityOfServiceLevel.ExactlyOnce }).Matches(message)).IsFalse();
        await Assert.That((filter with { Retain = false }).Matches(message)).IsFalse();
        await Assert.That((filter with { Origin = MessageOrigin.Client }).Matches(message)).IsFalse();
    }

    /// <summary>Gets the payloads of a batch.</summary>
    /// <param name="batch">The batch.</param>
    /// <returns>The payload texts.</returns>
    private static List<string> GetPayloads(MessageBatch batch)
    {
        List<string> payloads = [];
        foreach (var message in batch.Messages)
        {
            payloads.Add(message.Message.Payload);
        }

        return payloads;
    }
}
