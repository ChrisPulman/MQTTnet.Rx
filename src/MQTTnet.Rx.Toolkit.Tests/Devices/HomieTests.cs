// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Devices;

/// <summary>Verifies the recognition of Homie devices.</summary>
public sealed class HomieTests
{
    /// <summary>The key of the device with separate attributes.</summary>
    private const string Key = "Homie 4 car";

    /// <summary>The data type of the value.</summary>
    private const string Integer = "integer";

    /// <summary>The name of the value.</summary>
    private const string Speed = "Speed";

    /// <summary>Checks a device whose attributes have topics of their own.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task AttributesAreReadAsync()
    {
        var feed = new DeviceFeed();
        feed.Send("homie/car/engine/speed", "50");
        feed.Send("homie/car/engine/speed/$name", Speed);
        feed.Send("homie/car/engine/speed/$unit", "km/h");
        feed.Send("homie/car/engine/speed/$datatype", Integer);
        feed.Send("homie/car/engine/speed/$settable", "true");
        feed.Send("homie/car/$name", "Car");
        feed.Send("homie/car/$state", "ready");
        feed.Send("homie/car/$fw/version", "1");
        feed.Send("homie/car/$stats/a/b", "1");
        feed.Send("homie/car/engine/$name", "Engine");
        feed.Send("homie/car/engine/$a/b", "1");
        await Assert.That(feed.Devices[Key]).IsEqualTo(new("Car", "Homie 4", DeviceStatus.Online, string.Empty, 1, DateTimeOffset.UnixEpoch, string.Empty));
        await Assert.That(feed.Find(Key, Speed)).IsEqualTo(new("engine/speed", Speed, Integer, "km/h", "homie/car/engine/speed", "50"));
        feed.Send("homie/car/$name", string.Empty);
        await Assert.That(feed.Devices[Key].Name).IsEqualTo("car");
    }

    /// <summary>Checks the description of version 5.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DescriptionIsReadAsync()
    {
        const string key = "Homie 5 car";
        var feed = new DeviceFeed();
        feed.Send("homie/5/car/engine/speed", "50");
        feed.Send("homie/5/car/$description", """
            {"name":"Car","type":"vehicle","nodes":{"engine":{"name":"Engine","properties":{"speed":{"name":"Speed","datatype":"integer","unit":"km/h"},"on":{"datatype":"boolean"}}},"empty":{}}}
            """);
        await Assert.That(feed.Devices[key].Name).IsEqualTo("Car");
        await Assert.That(feed.Devices[key].Model).IsEqualTo("vehicle");
        await Assert.That(feed.Find(key, "Engine Speed")).IsEqualTo(new("engine/speed", "Engine Speed", Integer, "km/h", "homie/5/car/engine/speed", "50"));
        await Assert.That(feed.Find(key, "Engine on")!.Topic).IsEqualTo("homie/5/car/engine/on");
        feed.Send("homie/5/car/$description", "{}");
        await Assert.That(feed.Devices[key].Name).IsEqualTo("Car");
    }

    /// <summary>Checks the display of each state.</summary>
    /// <param name="state">The state.</param>
    /// <param name="status">The displayed state.</param>
    /// <param name="note">The displayed note.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("alert", (int)DeviceStatus.Online, "State: alert")]
    [Arguments("lost", (int)DeviceStatus.Offline, "State: lost")]
    [Arguments("sleeping", (int)DeviceStatus.Offline, "State: sleeping")]
    [Arguments("disconnected", (int)DeviceStatus.Offline, "State: disconnected")]
    [Arguments("init", (int)DeviceStatus.Unknown, "State: init")]
    [Arguments("", (int)DeviceStatus.Unknown, "State: removed")]
    public async Task StateIsShownAsync(string state, int status, string note)
    {
        var feed = new DeviceFeed();
        feed.Send("homie/car/$state", state);
        await Assert.That(feed.Devices[Key].Status).IsEqualTo((DeviceStatus)status);
        await Assert.That(feed.Devices[Key].Note).IsEqualTo(note);
    }

    /// <summary>Checks that broadcasts and short topics do not create devices.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("homie")]
    [Arguments("homie/5")]
    [Arguments("homie/5/car")]
    [Arguments("homie/$broadcast/alert")]
    public async Task OtherTopicIsIgnoredAsync(string topic)
    {
        var feed = new DeviceFeed();
        feed.Send(topic, "1");
        await Assert.That(feed.Devices).IsEmpty();
    }
}
