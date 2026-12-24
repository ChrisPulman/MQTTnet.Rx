// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Devices;

/// <summary>Verifies the limits that protect the memory against large brokers.</summary>
public sealed class DeviceLimitTests
{
    /// <summary>Checks that every convention stops at the limit of devices.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DevicesAreLimitedAsync()
    {
        var feed = new DeviceFeed();
        for (var index = 0; index < DeviceStore.MaximumDevices; index++)
        {
            feed.Send($"homie/d{index.ToString(CultureInfo.InvariantCulture)}/$state", "ready");
        }

        await Assert.That(feed.LastChanges!.DroppedCount).IsEqualTo(0);
        string[] topics = ["homie/a/$state", "homeassistant/sensor/a/config", "tasmota/discovery/a/config", "STATE/a", "spBv1.0/a/NBIRTH/b"];
        foreach (var topic in topics)
        {
            feed.Send(topic, "{}");
        }

        await Assert.That(feed.LastChanges!.DroppedCount).IsEqualTo(topics.Length);
        await Assert.That(feed.LastChanges.DeviceCount).IsEqualTo(DeviceStore.MaximumDevices);
        feed.Registry.Clear();
        await Assert.That(feed.Registry.TakeChanges().DeviceCount).IsEqualTo(0);
    }

    /// <summary>Checks that the values of a device are limited.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ValuesAreLimitedAsync()
    {
        var feed = new DeviceFeed();
        for (var index = 0; index <= Device.MaximumEntities; index++)
        {
            feed.Send($"homie/a/n/{index.ToString(CultureInfo.InvariantCulture)}", "1");
        }

        await Assert.That(feed.Devices["Homie 4 a"].EntityCount).IsEqualTo(Device.MaximumEntities);
        await Assert.That(feed.LastChanges!.DroppedCount).IsEqualTo(1);
        const string topic = "homeassistant/sensor/full/config";
        feed.Send(topic, """{"stat_t":"full"}""");
        await Assert.That(feed.Find($"Home Assistant {topic}", "full")).IsNotNull();
    }

    /// <summary>Checks that configuration topics and waiting messages are limited.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TopicsAreLimitedAsync()
    {
        const string format = """{"stat_t":"$","dev":{"ids":"#"}}""";
        var feed = new DeviceFeed();
        for (var index = 0; index <= DeviceStore.MaximumTopics; index++)
        {
            var text = index.ToString(CultureInfo.InvariantCulture);
            var device = (index % DeviceStore.MaximumDevices).ToString(CultureInfo.InvariantCulture);
            feed.Send($"homeassistant/sensor/{text}/config", format.Replace("$", text, StringComparison.Ordinal).Replace("#", device, StringComparison.Ordinal));
        }

        await Assert.That(feed.LastChanges!.DroppedCount).IsEqualTo(1);
        feed.Send("0", "late");
        await Assert.That(feed.Find("Home Assistant 0", "0")!.Value).IsEqualTo("late");
    }

    /// <summary>Checks that large payloads are shortened or ignored.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LargePayloadIsNotKeptAsync()
    {
        const int waiting = 2000;
        const int large = (1024 * 1024) + 1;
        const string topic = "homeassistant/sensor/a/config";
        const string key = $"Home Assistant {topic}";
        const string configuration = """{"stat_t":"a"}""";
        var text = new string('x', waiting);
        var feed = new DeviceFeed();
        feed.Send("a", text);
        feed.Send(topic, configuration);
        await Assert.That(feed.Find(key, "a")!.Value).IsEmpty();
        feed.Send("a", text);
        await Assert.That(feed.Find(key, "a")!.Value).EndsWith("x…");
        feed.Send("a", new byte[large], false);
        await Assert.That(feed.LastChanges!.Devices).IsEmpty();
        await Assert.That(feed.Registry.GetEntities("missing")).IsEmpty();
    }
}
