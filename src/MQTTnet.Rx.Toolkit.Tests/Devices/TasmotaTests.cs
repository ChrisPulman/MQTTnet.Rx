// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Devices;

/// <summary>Verifies the recognition of Tasmota devices.</summary>
public sealed class TasmotaTests
{
    /// <summary>The key of the device.</summary>
    private const string Key = "Tasmota 112233445566";

    /// <summary>The configuration topic.</summary>
    private const string Topic = "tasmota/discovery/112233445566/config";

    /// <summary>Checks that a configuration names the device and its topics.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ConfigurationIsReadAsync()
    {
        const int entities = 4;
        var feed = new DeviceFeed();
        feed.Send("status/plug/LWT", "Up");
        feed.Send(Topic, """
            {"ip":"192.0.2.10","dn":"Plug","hn":"plug-1","mac":"112233445566","md":"Sonoff","sw":"14.1","t":"plug","ft":"%prefix%/%topic%/",
             "tp":["cmnd","stat","status"],"onln":"Up","ofln":"Down","rl":[1,0,2]}
            """);
        await Assert.That(feed.Devices[Key]).IsEqualTo(new("Plug", "Tasmota", DeviceStatus.Online, "Sonoff 14.1", entities, DateTimeOffset.UnixEpoch, "IP address 192.0.2.10"));
        await Assert.That(feed.Find(Key, "POWER3")!.Topic).IsEqualTo("stat/plug/POWER3");
        feed.Send("status/plug/SENSOR", """{"Power":5}""");
        await Assert.That(feed.Find(Key, "Sensors")!.Value).IsEqualTo("""{"Power":5}""");
        feed.Send("status/plug/LWT", "Down");
        await Assert.That(feed.Devices[Key].Status).IsEqualTo(DeviceStatus.Offline);
        feed.Send(Topic, string.Empty);
        await Assert.That(feed.Devices).IsEmpty();
    }

    /// <summary>Checks the usual topics of a device with an incomplete configuration.</summary>
    /// <param name="payload">The configuration.</param>
    /// <param name="topic">The topic of the relay or of the state.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("""{"t":"plug","rl":[1]}""", "stat/plug/POWER")]
    [Arguments("""{"hn":"h","mac":"m","ft":"%id%/%hostname%/%prefix%","rl":[1],"tp":["cmnd"]}""", "m/h/stat/POWER")]
    [Arguments("""{"t":"plug","rl":[null,0]}""", "tele/plug/SENSOR")]
    [Arguments("{", "tele//SENSOR")]
    public async Task UsualTopicsAreUsedAsync(string payload, string topic)
    {
        var feed = new DeviceFeed();
        feed.Send(Topic, payload);
        await Assert.That(feed.Registry.GetEntities(Key)[^1].Topic).IsEqualTo(topic);
        await Assert.That(feed.Devices[Key].Name).IsEqualTo("112233445566");
    }

    /// <summary>Checks that other topics do not create devices.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OtherTopicIsIgnoredAsync()
    {
        var feed = new DeviceFeed();
        feed.Send("tasmota/discovery/112233445566/sensors", "{}");
        await Assert.That(feed.Devices).IsEmpty();
    }
}
