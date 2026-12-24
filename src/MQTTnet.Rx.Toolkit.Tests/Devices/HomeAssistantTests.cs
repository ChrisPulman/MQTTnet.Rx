// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Devices;

/// <summary>Verifies the recognition of Home Assistant discovery topics.</summary>
public sealed class HomeAssistantTests
{
    /// <summary>The key of the device.</summary>
    private const string Key = "Home Assistant 0x01";

    /// <summary>The topic that shows whether the device is reachable.</summary>
    private const string AvailabilityTopic = "zigbee/kitchen/available";

    /// <summary>The topic of the temperature.</summary>
    private const string StateTopic = "zigbee/kitchen";

    /// <summary>The name of the temperature.</summary>
    private const string Temperature = "Temperature";

    /// <summary>The configuration topic of the temperature.</summary>
    private const string TemperatureTopic = "homeassistant/sensor/0x01/temperature/config";

    /// <summary>Checks that the entities of one device are combined and follow their topics.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EntitiesFormDeviceAsync()
    {
        const string humidityTopic = "homeassistant/sensor/0x01/humidity/config";
        const string device = """ "device":{"identifiers":["0x01"],"name":"Kitchen","manufacturer":"Acme","model":"T1","sw_version":"2.0"} """;
        const string availability = """ "availability":[{"topic":"zigbee/state"},{"topic":"zigbee/state"},1] """;
        const int entities = 2;
        var feed = new DeviceFeed();
        feed.Send(StateTopic, "21.5");
        feed.Send("zigbee/state", "online");
        feed.Send(TemperatureTopic, $$"""{"name":"Temperature","state_topic":"zigbee/kitchen","unit_of_measurement":"°C",{{availability}},{{device}}}""");
        feed.Send(humidityTopic, $$"""{"state_topic":"zigbee/humidity","availability_topic":"zigbee/kitchen/available","payload_available":"1","payload_not_available":"0",{{device}}}""");
        await Assert.That(feed.Devices).Count().IsEqualTo(1);
        await Assert.That(feed.Devices[Key]).IsEqualTo(new("Kitchen", "Home Assistant", DeviceStatus.Online, "Acme T1 2.0", entities, DateTimeOffset.UnixEpoch, string.Empty));
        await Assert.That(feed.Find(Key, Temperature)).IsEqualTo(new(TemperatureTopic, Temperature, "sensor", "°C", StateTopic, "21.5"));
        await Assert.That(feed.Find(Key, "humidity")!.Value).IsEmpty();
        feed.Send(AvailabilityTopic, "0");
        await Assert.That(feed.Devices[Key].Status).IsEqualTo(DeviceStatus.Offline);
        feed.Send(AvailabilityTopic, "?");
        await Assert.That(feed.Devices[Key].Status).IsEqualTo(DeviceStatus.Offline);
        feed.Send(AvailabilityTopic, "1");
        await Assert.That(feed.Devices[Key].Status).IsEqualTo(DeviceStatus.Online);
        feed.Send(StateTopic, "22");
        feed.Send(TemperatureTopic, $$"""{"name":"Temperature","state_topic":"zigbee/other",{{device}}}""");
        await Assert.That(feed.Find(Key, Temperature)!.Value).IsEqualTo("22");
        feed.Send(StateTopic, "23");
        await Assert.That(feed.LastChanges!.Devices).IsEmpty();
        feed.Send(TemperatureTopic, string.Empty);
        await Assert.That(feed.Devices[Key].EntityCount).IsEqualTo(1);
        feed.Send(humidityTopic, string.Empty);
        await Assert.That(feed.Devices).IsEmpty();
        feed.Send(humidityTopic, string.Empty);
        await Assert.That(feed.LastChanges!.Devices).IsEmpty();
    }

    /// <summary>Checks the abbreviated configuration of a device with several components.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ComponentsAreReadAsync()
    {
        const string topic = "homeassistant/device/0x01/config";
        const string start = """{"~":"plant/1","dev":{"ids":"0x01","name":"Line","mf":"Acme"},"avty_t":"~/lwt","pl_avail":"up","pl_not_avail":"down","stat_t":"~/state",""";
        var feed = new DeviceFeed();
        feed.Send(topic, start + """ "cmps":{"a":{"p":"switch","name":"Pump","cmd_t":"~/set","stat_t":"pump/~"},"b":{"p":"sensor","unit_of_meas":"bar"}}}""");
        feed.Send("plant/1/lwt", "up");
        feed.Send("plant/1/state", "7");
        await Assert.That(feed.Devices[Key].Status).IsEqualTo(DeviceStatus.Online);
        await Assert.That(feed.Find(Key, "Pump")).IsEqualTo(new($"{topic}#a", "Pump", "switch", string.Empty, "pump/plant/1", string.Empty));
        await Assert.That(feed.Find(Key, "b")).IsEqualTo(new($"{topic}#b", "b", "sensor", "bar", "plant/1/state", "7"));
        feed.Send(topic, start + """ "cmps":{"b":{"p":"sensor"}}}""");
        await Assert.That(feed.Registry.GetEntities(Key)).Count().IsEqualTo(1);
        await Assert.That(feed.Find(Key, "b")!.Value).IsEqualTo("7");
        feed.Send(topic, start + """ "cmps":[]}""");
        await Assert.That(feed.Devices[Key].EntityCount).IsEqualTo(0);
    }

    /// <summary>Checks that an entity can move to another device.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EntityMovesToOtherDeviceAsync()
    {
        var feed = new DeviceFeed();
        feed.Send(TemperatureTopic, """{"command_topic":"a/set","device":{"connections":[["mac","0x01"]]}}""");
        await Assert.That(feed.Registry.GetEntities(Key)[0].Topic).IsEqualTo("a/set");
        feed.Send(TemperatureTopic, """{"device":{"identifiers":[2]}}""");
        await Assert.That(feed.Devices).Count().IsEqualTo(1);
        await Assert.That(feed.Devices).ContainsKey("Home Assistant 2");
    }

    /// <summary>Checks that an entity without a usable device description is shown on its own.</summary>
    /// <param name="payload">The configuration.</param>
    /// <param name="note">The displayed problem.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("{", "The configuration is not a JSON object.")]
    [Arguments("[]", "The configuration is not a JSON object.")]
    [Arguments("{}", "")]
    [Arguments("""{"device":{"identifiers":[]}}""", "")]
    [Arguments("""{"device":{"connections":[["mac"]]}}""", "")]
    [Arguments("""{"device":"0x01","name":null}""", "")]
    public async Task IncompleteConfigurationIsShownAsync(string payload, string note)
    {
        var feed = new DeviceFeed();
        feed.Send(TemperatureTopic, payload);
        var device = feed.Devices[$"Home Assistant {TemperatureTopic}"];
        await Assert.That(device.Name).IsEqualTo("temperature");
        await Assert.That(device.Note).IsEqualTo(note);
        await Assert.That(device.EntityCount).IsEqualTo(1);
    }

    /// <summary>Checks that other topics do not create devices and that a damaged text does no harm.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("homeassistant/status", "online")]
    [Arguments("homeassistant/sensor/a/state", "1")]
    [Arguments("homeassistant/sensor/a/b/c/config", "{}")]
    [Arguments(TemperatureTopic, """{"name":"\ud800"}""")]
    public async Task OtherContentIsIgnoredAsync(string topic, string payload)
    {
        var feed = new DeviceFeed();
        feed.Send(topic, payload);
        await Assert.That(feed.Devices).IsEmpty();
    }
}
