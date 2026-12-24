// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the search for messages that arrive once for each matching subscription.</summary>
public sealed class OverlapDetectorTests
{
    /// <summary>The topic of the messages.</summary>
    private const string Topic = "plant/value";

    /// <summary>The filter for all topics of the plant.</summary>
    private const string Wide = "plant/#";

    /// <summary>Checks that copies are collected in one row for each topic.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CopiesAreCollectedForEachTopicAsync()
    {
        const int copies = 3;
        using var script = new ExchangeScript();
        script.Subscribe(Topic, MqttClientSubscribeResultCode.GrantedQoS1);
        script.Subscribe("other/#", MqttClientSubscribeResultCode.GrantedQoS1);
        script.Subscribe(Wide, MqttClientSubscribeResultCode.GrantedQoS1);
        script.Subscribe("#", MqttClientSubscribeResultCode.NotAuthorized);
        for (var index = 0; index < copies; index++)
        {
            Receive(script, Topic, 1);
        }

        var rows = script.GetRows();
        await Assert.That(rows).Count().IsEqualTo(1);
        await Assert.That(rows[0].Name).IsEqualTo("Message QoS 0");
        await Assert.That(rows[0].StateText).IsEqualTo("Completed");
        await Assert.That(rows[0].FindingsText).IsEqualTo("Duplicate (2 repeats)");
        await Assert.That(rows[0].Explanation).Contains($"the topic filters {Topic} and {Wide} both match");
    }

    /// <summary>Checks that other messages are not copies.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OtherMessagesAreNoCopiesAsync()
    {
        const int longPause = 150;
        using var script = new ExchangeScript();
        script.Subscribe(Topic, MqttClientSubscribeResultCode.GrantedQoS1);
        Receive(script, Topic, 1);
        Receive(script, Topic, 1);
        await Assert.That(script.GetRows()).IsEmpty();
        script.Subscribe(Wide, MqttClientSubscribeResultCode.GrantedQoS1);
        Receive(script, Topic, 0);
        Receive(script, "plant/other", 1);
        script.ObserveClient(MqttPacketFlowDirection.Inbound, new MqttPublishPacket { Topic = Topic });
        script.Now += longPause * ExchangeScript.Step;
        Receive(script, Topic, 1);
        script.ObserveClient(MqttPacketFlowDirection.Outbound, new MqttPublishPacket { Topic = Topic, Payload = new([1]) });
        script.ObserveClient(MqttPacketFlowDirection.Inbound, CreateLarge());
        script.ObserveClient(MqttPacketFlowDirection.Inbound, CreateLarge());
        script.ObserveClient(MqttPacketFlowDirection.Inbound, new MqttPublishPacket { Topic = Topic });
        await Assert.That(script.GetRows()).IsEmpty();
    }

    /// <summary>Checks that the number of listed topics is limited.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task NumberOfTopicsIsLimitedAsync()
    {
        const int topics = 201;
        using var script = new ExchangeScript();
        script.Subscribe("#", MqttClientSubscribeResultCode.GrantedQoS1);
        script.Subscribe(Wide, MqttClientSubscribeResultCode.GrantedQoS1);
        for (var index = 0; index < topics; index++)
        {
            Receive(script, $"plant/{index}", 1);
            Receive(script, $"plant/{index}", 1);
        }

        Receive(script, "plant/200", 1);
        var rows = script.GetRows();
        await Assert.That(rows).Count().IsEqualTo(topics);
        await Assert.That(rows[0].FindingsText).IsEqualTo("Duplicate (2 repeats)");
    }

    /// <summary>Creates a message whose properties are too large to be kept.</summary>
    /// <returns>The packet.</returns>
    private static MqttPublishPacket CreateLarge() =>
        new() { Topic = Topic, UserProperties = [new("note", new byte[Packets.PacketEntry.MaximumBytes])] };

    /// <summary>Lets the client receive a message.</summary>
    /// <param name="script">The script.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="value">The payload.</param>
    private static void Receive(ExchangeScript script, string topic, byte value)
    {
        var publish = PacketFactory.CreatePublish(topic, MqttQualityOfServiceLevel.AtMostOnce, 0);
        publish.Payload = new([value]);
        script.ObserveClient(MqttPacketFlowDirection.Inbound, publish);
    }
}
