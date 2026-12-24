// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests.Devices;

/// <summary>Verifies the tables of devices and their values.</summary>
public sealed class DevicesViewModelTests
{
    /// <summary>The topic of a value.</summary>
    private const string SpeedTopic = "homie/car/engine/speed";

    /// <summary>The configuration topic of a second device.</summary>
    private const string SensorTopic = "homeassistant/sensor/a/config";

    /// <summary>Checks that rows keep their identity while their content changes.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RowsFollowMessagesAsync()
    {
        var clock = new ManualTimeProvider();
        await using var context = CreateContext(clock);
        using var devices = new DevicesViewModel(context);
        await Assert.That(devices.Summary).StartsWith("No devices yet.");
        Send(devices, "other", "1");
        Send(devices, SpeedTopic, "50");
        Send(devices, SensorTopic, """{"stat_t":"a"}""");
        await Assert.That(devices.Devices).IsEmpty();
        clock.Advance(DevicesViewModel.UpdateInterval);
        await Assert.That(devices.Summary).IsEqualTo("Devices: 2.");
        await Assert.That(devices.Devices).Count().IsEqualTo(1 + 1);
        await Assert.That(devices.Entities).IsEmpty();

        var car = devices.Devices[0];
        devices.SelectedDevice = car;
        devices.SelectedDevice = car;
        var speed = devices.Entities[0];
        await Assert.That(speed.Data.Value).IsEqualTo("50");
        Send(devices, "homie/car/$name", "Car");
        Send(devices, SpeedTopic, "60");
        Send(devices, SensorTopic, string.Empty);
        clock.Advance(DevicesViewModel.UpdateInterval);
        await Assert.That(devices.Devices).Count().IsEqualTo(1);
        await Assert.That(devices.Devices[0]).IsSameReferenceAs(car);
        await Assert.That(car.Data.Name).IsEqualTo("Car");
        await Assert.That(devices.Entities[0]).IsSameReferenceAs(speed);
        await Assert.That(speed.Data.Value).IsEqualTo("60");
        Send(devices, SensorTopic, "{}");
        clock.Advance(DevicesViewModel.UpdateInterval);
        await Assert.That(devices.Entities).Count().IsEqualTo(1);

        await devices.ClearCommand.Execute().FirstAsync();
        await Assert.That(devices.Devices).IsEmpty();
        await Assert.That(devices.Entities).IsEmpty();
        await Assert.That(devices.SelectedDevice).IsNull();
        await Assert.That(devices.Summary).IsEqualTo("Devices: 0.");
    }

    /// <summary>Checks that values disappear from the table when a device no longer describes them.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RemovedValueDisappearsAsync()
    {
        const string topic = "homeassistant/device/a/config";
        var clock = new ManualTimeProvider();
        await using var context = CreateContext(clock);
        using var devices = new DevicesViewModel(context);
        Send(devices, topic, """{"cmps":{"a":{"p":"sensor"},"b":{"p":"sensor"}}}""");
        clock.Advance(DevicesViewModel.UpdateInterval);
        devices.SelectedDevice = devices.Devices[0];
        await Assert.That(devices.Entities).Count().IsEqualTo(1 + 1);
        Send(devices, topic, """{"cmps":{"b":{"p":"sensor"}}}""");
        clock.Advance(DevicesViewModel.UpdateInterval);
        await Assert.That(devices.Entities).Count().IsEqualTo(1);
        await Assert.That(devices.Entities[0].Data.Name).IsEqualTo("b");
        Send(devices, topic, string.Empty);
        clock.Advance(DevicesViewModel.UpdateInterval);
        await Assert.That(devices.Entities).IsEmpty();
    }

    /// <summary>Checks that the user learns about devices or values that are not shown.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LimitIsExplainedAsync()
    {
        var clock = new ManualTimeProvider();
        await using var context = CreateContext(clock);
        using var devices = new DevicesViewModel(context);
        for (var index = 0; index <= Device.MaximumEntities; index++)
        {
            Send(devices, $"homie/car/engine/{index.ToString(CultureInfo.InvariantCulture)}", "1");
        }

        clock.Advance(DevicesViewModel.UpdateInterval);
        await Assert.That(devices.Summary).StartsWith("Devices: 1. Not shown: 1 devices or values,");
    }

    /// <summary>Checks that the workspace looks for devices in the messages of the session.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SessionMessagesAreExaminedAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var devices = host.Model.Devices;
        var message = new MqttApplicationMessageBuilder().WithTopic(SpeedTopic).WithPayload("50").Build();
        host.Session.Outputs.ReportMessage(new(host.Session.Outputs.Snapshot(message, "Client received"), default, null, null));
        clock.Advance(DevicesViewModel.UpdateInterval);
        await Assert.That(devices.Devices[0].Data.Name).IsEqualTo("car");
    }

    /// <summary>Creates shared services whose UI callbacks run at once.</summary>
    /// <param name="clock">The clock.</param>
    /// <returns>The services.</returns>
    private static ToolkitContext CreateContext(TimeProvider clock) => new(new FakeToolkitSession(), clock, static action => action());

    /// <summary>Sends a retained message.</summary>
    /// <param name="devices">Receives the message.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Send(DevicesViewModel devices, string topic, string payload) => devices.Observe(new(topic, Encoding.UTF8.GetBytes(payload), true, DateTimeOffset.UnixEpoch));
}
