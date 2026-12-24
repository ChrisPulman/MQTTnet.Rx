// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Threading;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Rx.Toolkit.Views;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests.Devices;

/// <summary>Verifies the views of devices and retained messages.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class DevicesViewTests
{
    /// <summary>The topic of a value.</summary>
    private const string SpeedTopic = "homie/car/engine/speed";

    /// <summary>Checks that the values of a selected device can be used in the workspace.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DeviceValueIsUsedAsync()
    {
        using var sink = RecordingLogSink.Install();
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var devices = host.Model.Devices;
        var window = new Window { Content = new DevicesView { DataContext = host.Model } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var use = window.FindNamed<Button>("UseDeviceTopicCommandButton");
        var add = window.FindNamed<Button>("AddDeviceTileCommandButton");
        var title = window.FindNamed<TextBlock>("SelectedDeviceTextBlock");
        await Assert.That(use.IsEffectivelyEnabled).IsFalse();
        await Assert.That(add.IsEffectivelyEnabled).IsFalse();
        await Assert.That(title.Text).IsEqualTo("Select a device to see its values");
        devices.Observe(new(SpeedTopic, "50"u8.ToArray(), true, DateTimeOffset.UnixEpoch));
        clock.Advance(DevicesViewModel.UpdateInterval);
        devices.SelectedDevice = devices.Devices[0];
        devices.SelectedEntity = devices.Entities[0];
        Dispatcher.UIThread.RunJobs();
        await Assert.That(title.Text).IsEqualTo("Values of car");
        await Assert.That(use.IsEffectivelyEnabled).IsTrue();
        use.Command!.Execute(use.CommandParameter);
        add.Command!.Execute(add.CommandParameter);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(host.Model.Publisher.Topic).IsEqualTo(SpeedTopic);
        await Assert.That(host.Model.Subscription.TopicFilter).IsEqualTo(SpeedTopic);
        await Assert.That(host.Model.DashboardTiles[0].Topic).IsEqualTo(SpeedTopic);
        await Assert.That(sink.Problems).IsEmpty();
        window.Close();
    }

    /// <summary>Checks that a selected retained message can be used in the workspace.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RetainedMessageIsUsedAsync()
    {
        const string topic = "plant/value";
        using var sink = RecordingLogSink.Install();
        await using var host = new ToolkitModelHost();
        var retained = host.Model.RetainedMessages;
        var window = new Window { Content = new RetainedView { DataContext = host.Model } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var add = window.FindNamed<Button>("AddRetainedTileCommandButton");
        await Assert.That(add.IsEffectivelyEnabled).IsFalse();
        add.Command!.Execute(add.CommandParameter);
        await Assert.That(host.Model.DashboardTiles).IsEmpty();
        retained.Messages = [new(topic, 1, MqttQualityOfServiceLevel.AtMostOnce, "1")];
        retained.SelectedMessage = retained.Messages[0];
        Dispatcher.UIThread.RunJobs();
        add.Command.Execute(add.CommandParameter);
        await Assert.That(host.Model.DashboardTiles[0].Topic).IsEqualTo(topic);
        await Assert.That(sink.Problems).IsEmpty();
        window.Close();
    }
}
